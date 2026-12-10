import { useState } from "react";
import { Button } from "@/components/ui/button";
import { FleetFields } from "./ui";
import { failure, useRequest, useText } from "./fuel-card-session";
import {
  command,
  limit,
  options,
  page,
  review,
  verifyReceipt,
  type Choice,
} from "./fuel-card-review-model";

type Page = ReturnType<typeof page>;
type Item = Page["items"][number];
type Command = ReturnType<typeof command>;
function Facts({ item }: { item: Item }) {
  const t = useText();
  return (
    <div className="flex flex-wrap gap-2">
      <bdi dir="ltr">{item.occurredOnUtc}</bdi>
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
  const [list, setList] = useState<Page | null>(null),
    [item, setItem] = useState<Item | null>(null),
    [detail, setDetail] = useState<ReturnType<typeof review> | null>(null);
  const [choice, setChoice] = useState<Choice | null>(null),
    [confirmed, setConfirmed] = useState(false),
    [retry, setRetry] = useState<Command | null>(null),
    [message, setMessage] = useState("");
  function clear() {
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
  function load(after: Page["next"]) {
    clear();
    setList(null);
    void run(
      async (post) =>
        page(
          await post("pending", JSON.stringify({ vehicleId, limit, after })),
          vehicleId,
        ),
      setList,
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
        onClick={() => load(null)}
      >
        {t("Load pending transactions", "عرض المعاملات المعلّقة")}
      </Button>
      <p role="status">{busy ? t("Working…", "جارٍ التنفيذ…") : message}</p>
      {list && (
        <>
          {!list.items.length && (
            <p role="status">
              {t(
                "No pending transactions for this vehicle.",
                "لا معاملات معلّقة لهذه المركبة.",
              )}
            </p>
          )}
          <ol className="space-y-3">
            {list.items.map((row, index) => (
              <li key={row.evidenceId} className="space-y-1 border-b pb-2">
                <Facts item={row} />
                <Button type="button" disabled={busy} onClick={() => open(row)}>
                  {t("Review row", "مراجعة الصف")} {index + 1}
                </Button>
              </li>
            ))}
          </ol>
          {list.next && (
            <Button
              type="button"
              disabled={busy}
              onClick={() => load(list.next)}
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
              ? {
                  matched: t("Linked", "مرتبطة"),
                  rejected: t("Rejected", "مرفوضة"),
                  unmatched: t("Open", "مفتوحة"),
                }[detail.latest.state] +
                " " +
                detail.latest.sequence
              : t("None", "لا يوجد")}
          </p>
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
          "Select a vehicle you manage. Only pending transactions appear. You can revisit a saved decision here until you leave this record. Decisions add history. Fuel entries remain the cost source.",
          "اختر مركبة تديرها. تظهر المعاملات المعلّقة فقط. يمكنك مراجعة القرار المحفوظ هنا حتى تغادر السجل. تُضاف القرارات إلى السجل التاريخي وتبقى سجلات الوقود مصدر التكلفة.",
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
