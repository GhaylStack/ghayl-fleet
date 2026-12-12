using System.Text;
using System.Text.Json;
using GhaylFleet.Modules.Reporting;
using GhaylFleet.Modules.Reporting.Rendering;
using Microsoft.Extensions.Options;
using Finbuckle.MultiTenant;
using Finbuckle.MultiTenant.Abstractions;
using GhaylFleet.Framework.Shared.Constants;
using GhaylFleet.Framework.Shared.Multitenancy;
using GhaylFleet.Modules.Identity.Contracts.Services;
using GhaylFleet.Modules.Identity.Domain;
using Microsoft.AspNetCore.Identity;
using ClosedXML.Excel;
using GhaylFleet.Modules.Billing.Contracts;
using GhaylFleet.Modules.Billing.Data;
using GhaylFleet.Modules.Billing.Domain;
using GhaylFleet.Modules.Identity.Contracts.Authorization;
using GhaylFleet.Modules.Organizations.Contracts.Authorization;
using GhaylFleet.Modules.Reporting.Contracts;
using Integration.Tests.Infrastructure;

namespace Integration.Tests.Tests.Reporting;

[Collection(GhaylCollectionDefinition.Name)]
public sealed class ReportAccessTests(GhaylWebApplicationFactory factory)
{
    private const string Base = "/api/v1/reports";
    private readonly AuthHelper _auth = new(factory);
    private readonly OrganizationScenario _org = new(factory);

    [Theory]
    [InlineData("en-US")]
    [InlineData("ar-OM")]
    [InlineData("pt-BR")]
    public async Task Catalog_discovers_localized_authorized_providers(string culture)
    {
        using var admin = await _auth.CreateRootAdminClientAsync();
        admin.DefaultRequestHeaders.AcceptLanguage.ParseAdd(culture);
        var rows = await admin.GetFromJsonAsync<List<ReportDefinition>>(Base);
        rows!.Select(r => r.Id).Order().ShouldBe(new[] { "billing", "directory", "fleet-costs", "fleet-summary", "tickets" });
        foreach (var row in rows!)
        {
            row.Formats.ShouldContain("xlsx");
            row.Name.ShouldNotBe(row.Id);
            row.Description.ShouldNotBeNullOrWhiteSpace();
            row.Columns.ShouldNotBeEmpty();
            row.Permissions.ShouldNotBeEmpty();
        }
    }

    [Fact]
    public async Task Fleet_summary_advertises_units_and_accepts_only_the_supported_scope_filter()
    {
        using var admin = await _auth.CreateRootAdminClientAsync();
        var catalog = await admin.GetFromJsonAsync<List<ReportDefinition>>(Base);
        var summary = catalog!.Single(x => x.Id == "fleet-summary");
        summary.Filters.ShouldContain("unitId");
        summary.Filters.ShouldNotContain("vehicleId");
        (await admin.GetFromJsonAsync<List<ReportUnit>>(Base + "/fleet-summary/units")).ShouldNotBeNull();
        using var empty = await admin.PostAsJsonAsync(Base + "/fleet-summary/preview", new { unitId = Guid.NewGuid() });
        empty.EnsureSuccessStatusCode();
        (await empty.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("totalCount").GetInt64().ShouldBe(0);
        using var invalid = await admin.PostAsJsonAsync(Base + "/fleet-summary/export/csv", new { vehicleId = Guid.NewGuid() });
        invalid.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData("fleet-costs", 13)]
    [InlineData("fleet-summary", 9)]
    public async Task Fleet_reports_export_a_typed_workbook_and_reject_unrelated_filters(string id, int columns)
    {
        using var admin = await _auth.CreateRootAdminClientAsync();
        var path = $"{Base}/{id}/export/xlsx";
        using var response = await admin.PostAsJsonAsync(path, new { from = "2026-01-01", to = "2026-01-31" });
        response.EnsureSuccessStatusCode();
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
        using var stream = await response.Content.ReadAsStreamAsync();
        using var workbook = new XLWorkbook(stream);
        workbook.Worksheet(1).Row(1).CellsUsed().Count().ShouldBe(columns);
        using var invalid = await admin.PostAsJsonAsync(path, new { status = "Active" });
        invalid.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        invalid.Headers.CacheControl!.NoStore.ShouldBeTrue();
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("ar-OM")]
    public async Task Fleet_cost_renderers_preserve_headers_literal_text_precision_and_blank_fields(string culture)
    {
        using var admin = await _auth.CreateRootAdminClientAsync();
        admin.DefaultRequestHeaders.AcceptLanguage.ParseAdd(culture);
        var catalog = await admin.GetFromJsonAsync<List<ReportDefinition>>(Base);
        var definition = catalog!.Single(x => x.Id == "fleet-costs");
        string[] labels = culture == "ar-OM"
            ? ["رمز المركبة", "التسجيل / اللوحة", "عملة مساحة العمل", "المسافة (km)", "تكلفة الوقود", "تكلفة الصيانة",
                "المصروفات الإضافية", "التكلفة الإجمالية", "التكلفة لكل كم", "طاقة الشحن (كيلوواط ساعة)", "تكلفة الشحن", "من تاريخ", "إلى تاريخ"]
            : ["Vehicle code", "Registration / plate", "Workspace currency", "Distance (km)", "Fuel cost", "Maintenance cost",
                "Additional expenses", "Total cost", "Cost per km", "Charging energy (kWh)", "Charging cost", "From date", "To date"];
        definition.Columns.Select(column => column.Label).ShouldBe(labels);
        object?[] row = ["=1+2", "REG", "OMR", 0m, 4.125m, 0m, 0m, 6.375m, null, 13.375m, 2.25m, "2026-01-01", "2026-01-31"];
        var doc = new ReportDocument(definition, new(), new([row], 1, []), "Test", "", culture, DateTime.UtcNow);
        var options = Options.Create(new ReportingOptions());
        var csv = Encoding.UTF8.GetString(await new CsvReportRenderer(options).RenderAsync(doc));
        csv.ShouldContain(string.Join(",", labels.Select(label => "\""+label+"\"")));
        csv.ShouldContain("\"'=1+2\",\"REG\",\"OMR\",0,4.125,0,0,6.375,\"\",13.375,2.25");
        using var stream = new MemoryStream(await new ExcelReportRenderer(options).RenderAsync(doc));
        using var workbook = new XLWorkbook(stream);
        var sheet = workbook.Worksheet(1);
        sheet.Cell("A2").HasFormula.ShouldBeFalse();
        sheet.Cell("A2").GetString().ShouldBe("=1+2");
        sheet.Cell("I2").IsEmpty().ShouldBeTrue();
        sheet.Cell("J2").DataType.ShouldBe(XLDataType.Number);
        sheet.Cell("J2").GetValue<decimal>().ShouldBe(13.375m);
    }

    [Theory]
    [InlineData("fleet-costs","export/xlsx")]
    [InlineData("fleet-summary","export/pdf")]
    [InlineData("directory","preview")]
    [InlineData("billing","export/csv")]
    [InlineData("tickets","preview")]
    public async Task Report_permission_does_not_grant_source_access(string id,string action)
    {
        using var admin = await _auth.CreateRootAdminClientAsync();
        var actor = await _org.CreateUserAsync(admin, ReportPermissions.View, ReportPermissions.Export);
        // Registration grants Basic, which includes ticket and billing reads. This fixture has only reporting rights.
        using var scope = factory.Services.CreateScope();
        var services = scope.ServiceProvider;
        var tenant = await services.GetRequiredService<IMultiTenantStore<AppTenantInfo>>().GetAsync("root");
        services.GetRequiredService<IMultiTenantContextSetter>().MultiTenantContext = new MultiTenantContext<AppTenantInfo>(tenant);
        var users = services.GetRequiredService<UserManager<GhaylUser>>();
        var registered = await users.FindByIdAsync(actor.Id.ToString());
        (await users.RemoveFromRoleAsync(registered!,RoleConstants.Basic)).Succeeded.ShouldBeTrue();
        await services.GetRequiredService<IUserPermissionService>().InvalidatePermissionCacheAsync(actor.Id.ToString(),CancellationToken.None);
        using var user = await _auth.CreateAuthenticatedClientAsync(actor.Email, TestConstants.DefaultPassword);
        using var response = await user.PostAsJsonAsync($"{Base}/{id}/{action}", new { });
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await response.Content.ReadAsStringAsync()).ShouldNotContain("totalCount");
    }

    [Fact]
    public async Task Directory_checks_inherited_scope_again_after_move_and_role_revocation()
    {
        using var admin = await _auth.CreateRootAdminClientAsync();
        var viewer = await _org.CreateUserAsync(admin, ReportPermissions.View, ReportPermissions.Export,
            IdentityPermissions.Users.View, OrganizationsPermissions.ManageMembers);
        var member = await _org.CreateUserAsync(admin);
        var type = await OrganizationScenario.TypeAsync(admin);
        var parent = await OrganizationScenario.UnitAsync(admin,type);
        var destination = await OrganizationScenario.UnitAsync(admin,type);
        var child = await OrganizationScenario.UnitAsync(admin,type,parent);
        var start = DateTimeOffset.UtcNow.AddHours(-1);
        await OrganizationScenario.PostIdAsync(admin,$"units/{parent}/grants",new { id=parent,userId=viewer.Id,
            permission=OrganizationsPermissions.ManageMembers, validFromUtc=start, includeDescendants=true });
        await OrganizationScenario.PostIdAsync(admin,$"units/{child}/memberships",new { id=child,userId=member.Id,
            validFromUtc=start, isPrimary=false });
        using var user = await _auth.CreateAuthenticatedClientAsync(viewer.Email,TestConstants.DefaultPassword);
        var filter = new { unitId=child };
        using var preview = await user.PostAsJsonAsync(Base+"/directory/preview",filter);
        preview.EnsureSuccessStatusCode();
        (await preview.Content.ReadAsStringAsync()).ShouldContain(member.Email);
        using var initial = await user.PostAsJsonAsync(Base+"/directory/export/csv",filter);
        initial.EnsureSuccessStatusCode();
        (await initial.Content.ReadAsStringAsync()).ShouldContain(member.Email);
        using var moved = await OrganizationScenario.MoveAsync(admin,child,destination);
        moved.EnsureSuccessStatusCode();
        using var hidden = await user.PostAsJsonAsync(Base+"/directory/export/csv",filter);
        hidden.EnsureSuccessStatusCode();
        (await hidden.Content.ReadAsStringAsync()).ShouldNotContain(member.Email);
        using var after = await user.PostAsJsonAsync(Base+"/directory/preview",filter);
        (await after.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("totalCount").GetInt64().ShouldBe(0);
        await _org.RemoveTestRoleAsync(viewer.Id);
        using var denied = await user.PostAsJsonAsync(Base+"/directory/export/csv",filter);
        denied.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData("vehicleId","00000000-0000-0000-0000-000000000001")]
    [InlineData("tenant","elsewhere")]
    [InlineData("status","unknown")]
    [InlineData("to","9999-12-31")]
    [InlineData("unitId","00000000-0000-0000-0000-000000000001")]
    public async Task Billing_rejects_undeclared_or_invalid_filters(string key,string value)
    {
        using var admin = await _auth.CreateRootAdminClientAsync();
        using var response = await admin.PostAsJsonAsync(Base+"/billing/preview", new Dictionary<string,string>{{key,value}});
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Global_invoice_store_is_filtered_before_paging_totals_and_export()
    {
        string suffix = Guid.NewGuid().ToString("N")[..8];
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BillingDbContext>();
        var own = Invoice.CreateDraft("root","R-"+suffix,2097,9,"USD");
        var other = Invoice.CreateDraft("outside-"+suffix,"F-"+suffix,2097,9,"USD");
        own.AddLineItem(InvoiceLineItemKind.BaseFee,"test",2,12.5m);
        other.AddLineItem(InvoiceLineItemKind.BaseFee,"test",3,99m);
        db.Invoices.AddRange(own,other);
        await db.SaveChangesAsync();
        try
        {
            using var admin = await _auth.CreateRootAdminClientAsync();
            var filter = new { from="2097-09-01", to="2097-09-30" };
            using var preview = await admin.PostAsJsonAsync(Base+"/billing/preview",filter);
            preview.EnsureSuccessStatusCode();
            var result = await preview.Content.ReadFromJsonAsync<JsonElement>();
            result.GetProperty("totalCount").GetInt64().ShouldBe(1);
            result.GetProperty("totals")[0].GetProperty("value").GetDecimal().ShouldBe(25m);
            using var csv = await admin.PostAsJsonAsync(Base+"/billing/export/csv",filter);
            csv.EnsureSuccessStatusCode();
            string contents = await csv.Content.ReadAsStringAsync();
            contents.ShouldContain(own.InvoiceNumber);
            contents.ShouldNotContain(other.InvoiceNumber);
            using var xlsx = await admin.PostAsJsonAsync(Base+"/billing/export/xlsx",filter);
            xlsx.EnsureSuccessStatusCode();
            using var stream = await xlsx.Content.ReadAsStreamAsync();
            using var workbook = new XLWorkbook(stream);
            workbook.Worksheet(1).Cell(2,5).GetValue<decimal>().ShouldBe(25);
        }
        finally
        {
            db.Invoices.RemoveRange(own,other);
            await db.SaveChangesAsync();
        }
    }
}
