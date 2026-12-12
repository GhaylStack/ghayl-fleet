import { useState } from "react";
import { FuelCardTime } from "./fuel-card-time";
import { Button } from "@/components/ui/button";
import { downloadFile } from "./csv";
import { FleetFields } from "./ui";
import { failure, useRequest, useText } from "./fuel-card-session";
import {
  command,
  decisionCountsCsv,
  historyPage,
  reviewedPage,
  limit,
  options,
  page,
  review,
  verifyReceipt,
  type Choice,
} from "./fuel-card-review-model";

type Page = ReturnType<typeof page>;
type Item = Page["items"][number];
type Reviewed = ReturnType<typeof reviewedPage>;
type Listing = { kind: "pending"; data: Page } | { kind: "reviewed"; data: Reviewed; after: Page["next"] };
type Command = ReturnType<typeof command>;
function Facts({ item }: { item: Item }) {
  const t = useText();
  return (
    <div className="flex flex-wrap gap-2">
      <FuelCardTime value={item.occurredOnUtc} />
      <bdi dir="ltr">
        {item.amount} {item.currency}
      </bdi>
      <span>
        {item.litres} {t("litres", "لتر")}
      </span>
    </div>
  );
}

function Queue({
  vehicleId,
  locked,
}: {
  vehicleId: string;
  locked: (value: boolean) => void;
}) {
  const t = useText(),
    { busy, run } = useRequest();
  const [list, setList] = useState<Listing | null>(null),
    [item, setItem] = useState<Item | null>(null),
    [detail, setDetail] = useState<ReturnType<typeof review> | null>(null);
  const [history, setHistory] = useState<ReturnType<typeof historyPage> | null>(null);
  const [choice, setChoice] = useState<Choice | null>(null),
    [confirmed, setConfirmed] = useState(false),
    [retry, setRetry] = useState<Command | null>(null),
    [message, setMessage] = useState("");
  function clear() {
    setHistory(null);
    setItem(null);
    setDetail(null);
    setChoice(null);
    setConfirmed(false);
    setRetry(null);
    setMessage("");
    locked(false);
  }
  function failed(status: number) {
    clear();
    setList(null);
    setMessage(failure(status, t));
  }
  function load(kind: Listing["kind"], after: Page["next"]) {
    clear();
    setList(null);
    void run(
      async (post): Promise<Listing> => {
        const raw = await post(kind, JSON.stringify({ vehicleId, limit, after }));
        return kind === "reviewed"
          ? { kind, data: reviewedPage(raw, vehicleId), after }
          : { kind, data: page(raw, vehicleId) };
      },
      setList,
      failed,
    );
  }
  function exportCounts() {
    if (!list || list.kind !== "reviewed" || !list.data.items.length || busy) return;
    locked(true);
    setMessage("");
    void run(
      async (post) => {
        const body = JSON.stringify({ vehicleId, limit, after: list.after });
        const current = reviewedPage(await post("reviewed", body), vehicleId);
        return decisionCountsCsv(list.data, current);
      },
      csv => {
        locked(false);
        downloadFile(new Blob([csv], { type: "text/csv;charset=utf-8" }), "fuel-review-page-counts.csv");
      },
      failed,
    );
  }
  function open(row: Item) {
    clear();
    setList(null);
    void run(
      async (post) =>
        review(
          await post("review", JSON.stringify({ evidenceId: row.evidenceId })),
          row.evidenceId,
        ),
      (r) => {
        setItem(row);
        setDetail(r);
      },
      failed,
    );
  }
  function loadHistory(beforeSequence: number | null) {
    if (!detail?.latest) return;
    const { evidenceId, latest } = detail;
    void run(
      async post => historyPage(
        await post("history", JSON.stringify({ evidenceId, beforeSequence })),
        beforeSequence === null ? latest.sequence : beforeSequence - 1,
      ),
      setHistory,
      failed,
    );
  }
  function send() {
    if (!detail || !choice || !confirmed) return;
    const sent = retry ?? command(detail, choice, crypto.randomUUID());
    setConfirmed(false);
    setMessage("");
    locked(true);
    void run(
      async (post) =>
        verifyReceipt(await post("decisions", JSON.stringify(sent)), sent),
      (sequence) => {
        locked(false);
        setRetry(null);
        setDetail(null);
        setHistory(null);
        setChoice(null);
        setMessage(
          t("Decision recorded. Sequence ", "حُفظ القرار. رقم التسلسل ") +
            sequence,
        );
      },
      (status) => {
        if ([400, 401, 403, 404, 409, 413, 415, 422].includes(status))
          return failed(status);
        setRetry(sent);
        setMessage(
          t(
            "Outcome unknown. Stay here to retry the identical decision. Leaving loses the retry key. Check the records before starting again.",
            "النتيجة غير مؤكدة. ابق هنا لإعادة القرار نفسه. تُفقد هوية المحاولة عند المغادرة. راجع السجلات قبل البدء من جديد.",
          ),
        );
      },
    );
  }
  const states = {
    matched: t("Linked", "مرتبطة"),
    rejected: t("Rejected", "مرفوضة"),
    unmatched: t("Open", "مفتوحة"),
  };
  const labels: Record<Choice, string> = {
    match: t(
      "Link the single verified entry",
      "ربط سجل الوقود الوحيد بعد التحقق",
    ),
    duplicate: t("Reject as duplicate", "رفض للتكرار"),
    unrelated: t("Reject as unrelated", "رفض لعدم الصلة"),
    disputed: t("Reject as disputed", "رفض لوجود اعتراض"),
    wrong: t("Undo an incorrect link", "إلغاء ربط خاطئ"),
    disputeLink: t("Undo a disputed link", "إلغاء ربط معترض عليه"),
    replace: t(
      "Correct the link using the verified entry",
      "تصحيح الربط بالسجل المتحقق منه",
    ),
    reopen: t("Reopen a rejected transaction", "إعادة فتح معاملة مرفوضة"),
  };
  return (
    <div className="space-y-3">
      <Button
        type="button"
        disabled={busy || !!retry}
        onClick={() => load("pending", null)}
      >
        {t("Load pending transactions", "عرض المعاملات المعلّقة")}
      </Button>
      <Button type="button" variant="outline" disabled={busy || !!retry} onClick={() => load("reviewed", null)}>
        {t("Revisit reviewed transactions", "عرض المعاملات التي سبق مراجعتها")}
      </Button>
      <p role="status">{busy ? t("Working…", "جارٍ التنفيذ…") : message}</p>
      {list && (
        <>
          {!list.data.items.length && (
            <p role="status">
              {list.kind === "reviewed"
                ? t("No reviewed transactions are available.", "لا توجد معاملات متاحة سبق مراجعتها.")
                : t("No pending transactions for this vehicle.", "لا معاملات معلّقة لهذه المركبة.")}
            </p>
          )}
          {list.kind === "reviewed" && list.data.items.length > 0 && (
            <div className="space-y-2">
              <p>{t(
                "Download only if permitted. The CSV counts current decisions on this page after checking access and refreshing the page. It excludes transaction details and amounts. Store the file securely.",
                "نزّل الملف فقط إذا كان التصدير مسموحًا لك. بعد تحديث الصفحة والتحقق من صلاحيتك، يعرض الملف عدد القرارات الحالية لكل حالة في هذه الصفحة فقط، دون تفاصيل المعاملات أو مبالغها. احفظه بأمان.",
              )}</p>
              <Button type="button" variant="outline" disabled={busy} onClick={exportCounts}>
                {t("Download decision counts for this page", "تنزيل أعداد قرارات هذه الصفحة")}
              </Button>
            </div>
          )}
          <ol className="space-y-3">
            {list.data.items.map((row, index) => (
              <li key={row.evidenceId} className="space-y-1 border-b pb-2">
                <Facts item={row} />
                {list.kind === "reviewed" && <p>
                  {states[list.data.items[index].state]} · {t("Sequence", "التسلسل")} {list.data.items[index].sequence}
                </p>}
                <Button type="button" disabled={busy} onClick={() => open(row)}>
                  {t("Review row", "مراجعة الصف")} {index + 1}
                </Button>
              </li>
            ))}
          </ol>
          {list.data.next && (
            <Button
              type="button"
              disabled={busy}
              onClick={() => load(list.kind, list.data.next)}
            >
              {t("Next page", "الصفحة التالية")}
            </Button>
          )}
        </>
      )}
      {item && <Facts item={item} />}
      {item && !detail && (
        <Button type="button" disabled={busy} onClick={() => open(item)}>
          {t("Review this decision again", "مراجعة هذا القرار مجددًا")}
        </Button>
      )}
      {detail && (
        <>
          <p>
            {t("Latest decision", "آخر قرار")} ·{" "}
            {detail.latest
              ? states[detail.latest.state] +
                " " +
                detail.latest.sequence
              : t("None", "لا يوجد")}
          </p>
          {detail.latest && <div className="space-y-2">
            <Button type="button" variant="outline" disabled={busy || !!retry} onClick={() => loadHistory(null)}>
              {t("Decision history", "سجل القرارات")}
            </Button>
            {history && <>
              <ol aria-label={t("Decision history", "سجل القرارات")}>
                {history.items.map(row => <li key={row.sequence} className="border-b py-2">
                  <span className="font-medium"><bdi>{row.sequence}</bdi> · {labels[row.choice]}</span>
                  <FuelCardTime value={row.reviewedOnUtc} />
                </li>)}
              </ol>
              {history.beforeSequence && <Button type="button" variant="outline" disabled={busy || !!retry}
                onClick={() => loadHistory(history.beforeSequence)}>
                {t("Earlier decisions", "قرارات أقدم")}
              </Button>}
            </>}
          </div>}
          <p>
            {detail.status === "ambiguous"
              ? t(
                  "Several entries fit. Linking is unavailable because they cannot be distinguished here.",
                  "تنطبق البيانات على أكثر من سجل. يتعذّر الربط لعدم إمكان التمييز بينها هنا.",
                )
              : detail.status === "conflict"
                ? t(
                    "The entry is already linked elsewhere.",
                    "السجل مرتبط بمعاملة أخرى.",
                  )
                : detail.available
                  ? t(
                      "One eligible entry matches the vehicle, time, amount and litres. Verify it against the fuel register before linking.",
                      "يطابق سجل مؤهل واحد المركبة والوقت والمبلغ والكمية. تحقّق منه في سجل الوقود قبل الربط.",
                    )
                  : t("No new eligible link.", "لا يوجد ربط جديد متاح.")}
          </p>
          <fieldset disabled={busy || !!retry} className="space-y-2">
            <legend>
              {t(
                "Choose a decision only if you can identify the transaction securely. Otherwise leave it pending.",
                "اختر قرارًا فقط إذا أمكن تحديد المعاملة بثقة. وإلا فاتركها معلّقة.",
              )}
            </legend>
            {options(detail).map((key) => (
              <label className="block" key={key}>
                <input
                  type="radio"
                  name="fuel-review-choice"
                  checked={choice === key}
                  onChange={() => {
                    setChoice(key);
                    setConfirmed(false);
                  }}
                />{" "}
                {labels[key]}
              </label>
            ))}
          </fieldset>
          {choice && (
            <>
              <label className="block">
                <input
                  type="checkbox"
                  disabled={busy}
                  checked={confirmed}
                  onChange={(e) => setConfirmed(e.currentTarget.checked)}
                />{" "}
                {t("I confirm this recorded decision", "أؤكد تسجيل هذا القرار")}{" "}
                · {labels[choice]}
              </label>
              <Button
                type="button"
                disabled={busy || !confirmed}
                onClick={send}
              >
                {retry
                  ? t("Retry same decision", "إعادة القرار نفسه")
                  : t("Record decision", "تسجيل القرار")}
              </Button>
            </>
          )}
          {retry && (
            <Button
              type="button"
              variant="outline"
              disabled={busy}
              onClick={clear}
            >
              {t("Discard retry key", "التخلي عن هوية المحاولة")}
            </Button>
          )}
        </>
      )}
    </div>
  );
}
export function FuelCardReview() {
  const t = useText(),
    [vehicle, setVehicle] = useState(""),
    [locked, setLocked] = useState(false);
  return (
    <section className="space-y-3">
      <h2 className="font-semibold">
        {t("Review fuel transactions", "مراجعة معاملات الوقود")}
      </h2>
      <p>
        {t(
          "Select a vehicle you manage. Choose pending transactions or reopen a reviewed record. Reopened transactions may appear in both lists. Decisions add history. Fuel entries remain the cost source.",
          "اختر مركبة تديرها. اعرض المعاملات المعلّقة أو راجع قرارًا سابقًا. قد تظهر المعاملة المعاد فتحها في القائمتين. تُضاف القرارات إلى السجل التاريخي وتبقى سجلات الوقود مصدر التكلفة.",
        )}
      </p>
      <FleetFields
        fields={[{ name: "vehicleId", type: "vehicle", required: true }]}
        values={{ vehicleId: vehicle }}
        scopePermission="Manage"
        disabled={locked}
        onChange={(_, value) => setVehicle(String(value ?? ""))}
      />
      {vehicle && (
        <Queue key={vehicle} vehicleId={vehicle} locked={setLocked} />
      )}
    </section>
  );
}
