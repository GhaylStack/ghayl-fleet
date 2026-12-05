using GhaylFleet.Framework.Web.Modules;
using System.Runtime.CompilerServices;

[assembly: FshModule(typeof(GhaylFleet.Modules.Identity.IdentityModule), 100)]
[assembly: InternalsVisibleTo("Identity.Tests")]
[assembly: InternalsVisibleTo("Integration.Tests")]