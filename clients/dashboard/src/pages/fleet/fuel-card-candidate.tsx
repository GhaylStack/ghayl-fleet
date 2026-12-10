import { FuelCardReview } from "./fuel-card-review";
import { decodeJwt } from "@/auth/jwt";
import { useEffect, useRef, useState, useSyncExternalStore } from "react";
import { Button } from "@/components/ui/button";
import { useAuth } from "@/auth/use-auth";
import { tokenStore } from "@/auth/token-store";
import { useFleet } from "./context";
import { FuelCardCsvError } from "./fuel-card-csv";
import { checkedCount, maxBytes, prepare } from "./fuel-card-model";
import { failure, useRequest, useText } from "./fuel-card-session";

function ImportPanel() {
  const t = useText();
  const { busy, run } = useRequest();
  // Keep source references out of rendered rows, forms, URLs and shared caches.
  const payload = useRef<string | null>(null);
  const [rows, setRows] = useState<ReturnType<typeof prepare>["preview"]>([]);
  const [validated, setValidated] = useState(false),
    [confirmed, setConfirmed] = useState(false);
  const [message, setMessage] = useState("");
  const [offset, setOffset] = useState(0);
  function clear() {
    setOffset(0);
    payload.current = null;
    setRows([]);
    setValidated(false);
    setConfirmed(false);
    setMessage("");
  }
  function select(file: File) {
    clear();
    let row = 0;
    void run(
      async () => {
        if (file.size > maxBytes) throw Error();
        try {
          return prepare(await file.arrayBuffer());
        } catch (e) {
          if (e instanceof FuelCardCsvError) row = e.row ?? 0;
          throw e;
        }
      },
      (batch) => {
        payload.current = batch.body;
        setRows(batch.preview);
        setMessage(
          t("Local preview. No rows sent.", "معاينة محلية. لم تُرسل أي صفوف."),
        );
      },
      () =>
        setMessage(
          t(
            "Check UTF-8, headers, values, duplicates and both size limits.",
            "تحقّق من ترميز UTF-8 والعناوين والقيم والتكرار وحدود الحجم.",
          ) + (row ? " " + t("Data row ", "صف البيانات ") + row : ""),
        ),
    );
  }
  function submit(write: boolean) {
    const body = payload.current;
    if (!body || !rows.length || (write && (!validated || !confirmed))) return;
    setConfirmed(false);
    setValidated(false);
    setMessage("");
    void run(
      async (post) =>
        checkedCount(
          await post(write ? "import" : "validate", body),
          write ? "imported" : "validated",
          rows.length,
        ),
      (count) => {
        if (write) clear();
        else setValidated(true);
        setMessage(
          (write
            ? t("Imported rows ", "الصفوف المستوردة ")
            : t("Validated rows ", "الصفوف التي تم التحقق منها ")) + count,
        );
      },
      (status) => {
        clear();
        setMessage(
          failure(status, t) +
            (write
              ? " " +
                t(
                  "Check pending transactions before another import.",
                  "راجع المعاملات المعلّقة قبل إعادة الاستيراد.",
                )
              : ""),
        );
      },
    );
  }
  return (
    <section className="space-y-3">
      <h2 className="font-semibold">
        {t("Import fuel transactions", "استيراد معاملات الوقود")}
      </h2>
      <p>
        {t(
          "Use only approved transaction references. Never include card numbers, PINs, credentials or notes. Provider and transaction references stay hidden in the preview. Validation sends the canonical rows, including both references, to this workspace. Import stores evidence without creating fuel costs.",
          "استخدم مراجع معاملات معتمدة فقط. لا تُدرج أرقام البطاقات أو الأرقام السرية أو بيانات الدخول أو الملاحظات. تخفي المعاينة مرجعي المزوّد والمعاملة. يرسل التحقق الصفوف الموحّدة مع المرجعين إلى مساحة العمل هذه. يحفظ الاستيراد المعاملات دون إنشاء تكاليف وقود.",
        )}
      </p>
      <p>
        {t(
          "UTF-8 CSV, 1–500 rows. Each of the file and the resulting JSON must fit 1 MiB. Only the odometer value may be blank.",
          "ملف CSV بترميز UTF-8 من صف واحد إلى ٥٠٠ صف. الحد الأقصى لكل من الملف وبيانات JSON الناتجة هو ١ ميبيبايت. يمكن ترك قيمة العدّاد فقط فارغة.",
        )}
      </p>
      <code dir="ltr" className="block break-all">
        provider,transactionId,vehicleCode,occurredAt,amount,currency,litres,odometerKm
      </code>
      <label className="grid gap-1">
        {t("Choose a local CSV for preview", "اختر ملف CSV محليًا للمعاينة")}
        <input
          type="file"
          accept=".csv,text/csv"
          disabled={busy}
          onChange={(e) => {
            const file = e.currentTarget.files?.[0];
            e.currentTarget.value = "";
            if (file) select(file);
          }}
        />
      </label>
      <p role="status">{busy ? t("Working…", "جارٍ التنفيذ…") : message}</p>
      {rows.length > 0 && (
        <>
          <p>
            {t("Rows", "الصفوف")} {rows.length}
          </p>
          <ol
            className="space-y-2 rounded border p-3"
            start={offset + 1}
            aria-label={t("Local preview", "المعاينة المحلية")}
          >
            {rows.slice(offset, offset + 20).map((r, i) => (
              <li key={i} className="grid gap-1 border-b pb-2 sm:grid-cols-2">
                <span>
                  {offset + i + 1} · {t("Vehicle", "المركبة")}{" "}
                  <bdi>{r.vehicleCode}</bdi>
                </span>
                <bdi dir="ltr">{r.occurredAt}</bdi>
                <bdi dir="ltr">
                  {r.amount} {r.currency}
                </bdi>
                <span>
                  {r.litres} {t("litres", "لتر")}
                </span>
                <span>
                  {t("Odometer (km)", "العدّاد (كم)")} {r.odometerKm ?? "—"}
                </span>
              </li>
            ))}
          </ol>
          {rows.length > 20 && (
            <div className="flex flex-wrap items-center gap-2">
              <Button
                type="button"
                variant="outline"
                disabled={!offset || busy}
                onClick={() => setOffset(offset - 20)}
              >
                {t("Previous", "السابق")}
              </Button>
              <span role="status">
                <bdi dir="ltr">
                  {offset + 1}–{Math.min(rows.length, offset + 20)} /{" "}
                  {rows.length}
                </bdi>
              </span>
              <Button
                type="button"
                variant="outline"
                disabled={offset + 20 >= rows.length || busy}
                onClick={() => setOffset(offset + 20)}
              >
                {t("Next", "التالي")}
              </Button>
            </div>
          )}
          <Button type="button" disabled={busy} onClick={() => submit(false)}>
            {t("Send for validation", "إرسال للتحقق")}
          </Button>
          {validated && (
            <>
              <label className="block">
                <input
                  type="checkbox"
                  checked={confirmed}
                  disabled={busy}
                  onChange={(e) => setConfirmed(e.currentTarget.checked)}
                />{" "}
                {t(
                  "I reviewed all rows and approve storing these references.",
                  "راجعت جميع الصفوف وأوافق على حفظ هذه المراجع.",
                )}
              </label>
              <Button
                type="button"
                disabled={busy || !confirmed}
                onClick={() => submit(true)}
              >
                {t("Import reviewed rows", "استيراد الصفوف المراجعة")}
              </Button>
            </>
          )}
          <Button
            type="button"
            variant="outline"
            disabled={busy}
            onClick={clear}
          >
            {t("Clear preview", "مسح المعاينة")}
          </Button>
        </>
      )}
    </section>
  );
}

function subscribe(listener: () => void) {
  const off = tokenStore.subscribe(listener);
  window.addEventListener("storage", listener);
  return () => {
    off();
    window.removeEventListener("storage", listener);
  };
}
function identity() {
  const c = decodeJwt(tokenStore.getAccessToken());
  return c?.sub && !c.act_sub && c.tenant === tokenStore.getTenant()
    ? JSON.stringify([c.tenant, c.sub])
    : "";
}
// Isolated test composition only. No route, navigation, environment switch or automatic request.
export function FuelCardCandidate({
  approved = false,
}: {
  approved?: boolean;
}) {
  const { tenant, can } = useFleet();
  const { user, impersonation } = useAuth();
  const [epoch, setEpoch] = useState(0);
  useEffect(() => {
    const reset = () => setEpoch((n) => n + 1);
    window.addEventListener("pagehide", reset);
    return () => {
      window.removeEventListener("pagehide", reset);
    };
  }, []);
  const active = useSyncExternalStore(subscribe, identity, () => "");
  if (
    !approved ||
    !tenant ||
    !user ||
    impersonation ||
    !can("Manage") ||
    active !== JSON.stringify([tenant, user.id])
  )
    return null;
  return (
    <div
      key={JSON.stringify([tenant, user.id, epoch])}
      className="min-w-0 space-y-6 text-sm leading-relaxed [overflow-wrap:anywhere] [&_button]:max-w-full [&_button]:whitespace-normal [&_button]:h-auto [&_button]:min-h-10 [&_input]:max-w-full"
    >
      <ImportPanel />
      <FuelCardReview />
    </div>
  );
}
