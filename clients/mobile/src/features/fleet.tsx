import { useEffect, useRef, useState } from "react";
import { Alert, AppState } from "react-native";
import { randomUUID } from "expo-crypto";
import { api, call } from "../native";
import { meterText } from "../tripActions";
import { ApiError } from "../session";
import {
  Button,
  Card,
  Field,
  Row,
  Txt,
  Feedback,
  useAction,
  useData,
  useUI,
} from "../ui";
import {
  hasLocalInspections,
  cipherAvailable,
  unlock,
  purgeInspections,
  type Box,
} from "../inspectionStore";
import {
  acknowledged,
  blank,
  rejection,
  submission,
  type Draft,
  type Entry,
  type Grant,
  type Item,
} from "../inspectionQueue";

const words = {
  unlock: ["Unlock inspections", "فتح الفحوص", "Desbloquear inspeções"],
  lock: ["Lock", "قفل", "Bloquear"],
  local: [
    "Only use this on a private device. Anyone enrolled in its biometrics may unlock drafts. Save before leaving or switching apps.",
    "استخدم جهازًا شخصيًا فقط. يمكن لكل من سُجلت بياناته الحيوية فتح المسودات. احفظ قبل المغادرة أو تبديل التطبيق.",
    "Use apenas em dispositivo pessoal. Toda biometria cadastrada pode abrir rascunhos. Salve antes de sair.",
  ],
  unavailable: [
    "Encrypted storage requires a native SQLCipher build and enrolled biometrics.",
    "يتطلب التخزين المشفر إصدارًا أصليًا يدعم SQLCipher وبيانات حيوية مسجلة.",
    "Requer versão nativa com SQLCipher e biometria cadastrada.",
  ],
  reset: [
    "Erase local inspections",
    "مسح الفحوص المحلية",
    "Apagar inspeções locais",
  ],
  erase: [
    "Delete permanently from this device? Unsent changes will be lost. This cannot cancel a submission already received.",
    "هل تريد الحذف نهائيًا من هذا الجهاز؟ ستفقد التغييرات غير المرسلة. لن يُلغى أي إرسال وصل إلى الخادم.",
    "Apagar definitivamente deste dispositivo? Alterações não enviadas serão perdidas. Envios recebidos não serão cancelados.",
  ],
  cancel: ["Cancel", "إلغاء", "Cancelar"],
  safety: [
    "Report dangerous defects immediately and stop unsafe use. Saving locally does not update dispatch. Failed items request a block and repair on sync. A pass cannot lift a block.",
    "أبلغ عن العيوب الخطرة فورًا وأوقف الاستخدام غير الآمن. الحفظ المحلي لا يحدّث التشغيل. يطلب الفشل إيقاف المركبة وإصلاحها عند المزامنة. النجاح لا يرفع الحظر.",
    "Comunique riscos imediatamente e suspenda o uso inseguro. Salvar não atualiza a operação. Falhas solicitam bloqueio e reparo ao sincronizar. Aprovação não libera bloqueios.",
  ],
  prepare: [
    "Prepare online before disconnecting",
    "جهّز الفحص قبل انقطاع الاتصال",
    "Prepare antes de desconectar",
  ],
  offline: [
    "Local editing only. Close and retry the saved session when online to send.",
    "التعديل محلي فقط. أغلق الفحوص وأعد محاولة استعادة الجلسة عند الاتصال للإرسال.",
    "Edição local. Feche e tente restaurar a sessão ao reconectar para enviar.",
  ],
  empty: [
    "No saved inspections",
    "لا توجد فحوص محفوظة",
    "Nenhuma inspeção salva",
  ],
  none: [
    "No vehicles on this page",
    "لا مركبات في هذه الصفحة",
    "Nenhum veículo nesta página",
  ],
  next: ["Next", "التالي", "Próxima"],
  prev: ["Previous", "السابق", "Anterior"],
  draft: ["Saved draft", "مسودة محفوظة", "Rascunho salvo"],
  pending: [
    "Unconfirmed. Retry the same submission.",
    "الإرسال غير مؤكد. أعد المحاولة بالطلب نفسه.",
    "Sem confirmação. Repita o mesmo envio.",
  ],
  conflict: [
    "Conflict. Review the vehicle online before preparing a replacement.",
    "تعارض. راجع المركبة عبر الإنترنت قبل تجهيز فحص بديل.",
    "Conflito. Revise o veículo antes de preparar outra inspeção.",
  ],
  denied: [
    "Access denied or vehicle unavailable. Check with the workspace administrator.",
    "رُفض الوصول أو تعذّر العثور على المركبة. راجع مسؤول مساحة العمل.",
    "Acesso negado ou veículo indisponível. Consulte a administração.",
  ],
  revoked: [
    "Access denied or vehicle removed. Its local inspections were erased.",
    "رُفض الوصول أو أُزيلت المركبة. مُسحت فحوصها من الجهاز.",
    "Acesso negado ou veículo removido. As inspeções locais foram apagadas.",
  ],
  retry: [
    "Retry same submission",
    "إعادة إرسال الطلب نفسه",
    "Repetir o mesmo envio",
  ],
  checkCurrent: [
    "Check current vehicle",
    "مراجعة حالة المركبة الحالية",
    "Consultar veículo atual",
  ],
  current: [
    "Current odometer (km)",
    "القراءة الحالية (كم)",
    "Odômetro atual (km)",
  ],
  stale: [
    "Check that the inspection was not already recorded before creating a new one.",
    "تحقق من عدم تسجيل الفحص قبل إنشاء فحص جديد.",
    "Verifique se a inspeção já foi registrada antes de preparar outra.",
  ],
  invalid: [
    "Rejected. Review the data and prepare a corrected inspection.",
    "رُفض الطلب. راجع البيانات وجهّز فحصًا مصححًا.",
    "Rejeitado. Revise os dados e prepare uma correção.",
  ],
  meter: ["Odometer (km)", "عداد المسافة (كم)", "Odômetro (km)"],
  label: ["Check", "بند الفحص", "Item"],
  notes: [
    "Notes (required for failures)",
    "ملاحظات (إلزامية عند الفشل)",
    "Notas (obrigatórias para falhas)",
  ],
  pass: ["Pass", "سليم", "Aprovado"],
  fail: ["Fail", "خلل", "Falha"],
  "not-applicable": ["Not applicable", "لا ينطبق", "Não se aplica"],
  add: ["Add check", "إضافة بند", "Adicionar item"],
  drop: ["Remove check", "إزالة البند", "Remover item"],
  save: ["Save draft", "حفظ المسودة", "Salvar rascunho"],
  send: [
    "Send saved inspection",
    "إرسال الفحص المحفوظ",
    "Enviar inspeção salva",
  ],
  sent: [
    "Server confirmed receipt",
    "أكد الخادم الاستلام",
    "Recebimento confirmado",
  ],
  discard: ["Delete local copy", "حذف النسخة المحلية", "Excluir cópia local"],
  back: [
    "Close without saving edits",
    "إغلاق دون حفظ التعديلات",
    "Fechar sem salvar alterações",
  ],
  review: ["Open", "فتح", "Abrir"],
  incomplete: [
    "Save a meter reading and at least one applicable result. Name every check, choose a result and explain failures.",
    "احفظ قراءة العداد ونتيجة واحدة منطبقة على الأقل. سمِّ كل بند وحدد نتيجته واشرح أي خلل.",
    "Salve a leitura e um resultado aplicável. Nomeie cada item, selecione o resultado e explique falhas.",
  ],
} as const;
function useWords() {
  const u = useUI();
  return (k: keyof typeof words) =>
    words[k][u.lang === "ar" ? 1 : u.lang === "pt" ? 2 : 0];
}
export function useConfirmSessionChange() {
  const t = useWords(),
    u = useUI();
  return async (action: string) => {
    if (!(await hasLocalInspections())) return true;
    return new Promise<boolean>((resolve) =>
      Alert.alert(
        action,
        u.t("eraseWarning"),
        [
          { text: t("cancel"), style: "cancel", onPress: () => resolve(false) },
          { text: action, style: "destructive", onPress: () => resolve(true) },
        ],
        { cancelable: true, onDismiss: () => resolve(false) },
      ),
    );
  };
}
function erase(t: ReturnType<typeof useWords>, go: () => void) {
  Alert.alert(t("discard"), t("erase"), [
    { text: t("cancel"), style: "cancel" },
    { text: t("discard"), style: "destructive", onPress: go },
  ]);
}
export function Fleet({ offline = false }: { offline?: boolean }) {
  const u = useUI(),
    t = useWords(),
    a = useAction();
  const [available, setAvailable] = useState<boolean>(),
    [box, setBox] = useState<Box>();
  const live = useRef<{ stop: AbortController; box?: Box } | undefined>(
    undefined,
  );
  function lock() {
    const old = live.current;
    live.current = undefined;
    old?.stop.abort();
    void old?.box?.lock().catch(() => {});
    setBox(undefined);
  }
  useEffect(() => {
    let active = true;
    void cipherAvailable().then((v) => {
      if (active) setAvailable(v);
    });
    const listener = AppState.addEventListener("change", (state) => {
      if (state === "background") lock();
    });
    const session = api.signal;
    session.addEventListener("abort", lock);
    return () => {
      active = false;
      listener.remove();
      session.removeEventListener("abort", lock);
      lock();
    };
  }, []);
  useEffect(() => {
    if (!box) return;
    const timer = setInterval(() => {
      if (Date.now() >= box.expires) lock();
    }, 10000);
    return () => clearInterval(timer);
  }, [box]);
  if (box)
    return (
      <>
        <Button title={t("lock")} onPress={lock} />
        <Queue box={box} signal={box.signal} offline={offline} />
      </>
    );
  return (
    <Card>
      <Txt>{t("local")}</Txt>
      {available === undefined ? (
        <Txt>{u.t("loading")}</Txt>
      ) : available ? (
        <Button
          primary
          title={t("unlock")}
          disabled={a.busy}
          onPress={() =>
            void a.run(async () => {
              const actor = offline ? undefined : u.profile.id;
              if (!offline && !actor) throw Error("Missing profile");
              const stop = new AbortController();
              live.current = { stop };
              const opened = await unlock(
                api.origin,
                actor,
                stop.signal,
                t("unlock"),
              );
              if (stop.signal.aborted) {
                await opened.lock();
                return;
              }
              live.current = { stop, box: opened };
              setBox(opened);
            })
          }
        />
      ) : (
        <Txt>{t("unavailable")}</Txt>
      )}
      {!!a.message && <Txt>{a.message}</Txt>}
      <Button
        title={t("reset")}
        disabled={a.busy}
        onPress={() => erase(t, () => void a.run(purgeInspections))}
      />
    </Card>
  );
}
type Vehicle = { id: string; code: string; registration: string };
function Queue({
  box,
  signal,
  offline,
}: {
  box: Box;
  signal: AbortSignal;
  offline: boolean;
}) {
  const t = useWords(),
    u = useUI(),
    a = useAction();
  const [rows, setRows] = useState<Entry[]>(),
    [edit, setEdit] = useState<Draft>(),
    [page, setPage] = useState(1);
  const [sending, setSending] = useState<AbortController>();
  const vehicles = useData<{ items: Vehicle[]; totalCount: number }>(
    !offline && !edit
      ? "fleet/vehicles?permission=Permissions.Fleet.Maintain&pageSize=10&page=" +
          page
      : "",
  );
  const refresh = () => box.list().then(setRows);
  const setMessage = a.setMessage,
    errorMessage = u.t("error");
  useEffect(() => {
    void box.list().then(setRows, () => setMessage(errorMessage));
  }, [box, setMessage, errorMessage]);
  const status = a.message ? <Txt>{a.message}</Txt> : null;
  if (!rows) return <>{status ?? <Txt>{u.t("loading")}</Txt>}</>;
  const row = rows.find((r) => r.id === edit?.operationId);
  async function revoke(vehicleId: string) {
    setEdit(undefined);
    setRows(undefined);
    try {
      await box.revoke(vehicleId);
      await refresh();
      a.setMessage(t("revoked"));
    } catch {
      // Do not expose remaining records if secure erasure failed.
      a.setMessage(t("denied"));
    }
  }
  async function checkCurrent(vehicleId: string) {
    try {
      const current = await call<Vehicle & { odometerKm: number }>(
        "fleet/vehicles/" + encodeURIComponent(vehicleId),
      );
      signal.throwIfAborted();
      if (current.id !== vehicleId) throw Error("Vehicle mismatch");
      a.setMessage(
        t("current") + " · " + current.odometerKm + " · " + t("stale"),
      );
    } catch (error) {
      if (error instanceof ApiError && [403, 404].includes(error.status)) {
        await revoke(vehicleId);
        return;
      }
      throw error;
    }
  }
  async function send(id: string) {
    const stop = new AbortController(),
      cancel = () => stop.abort();
    signal.addEventListener("abort", cancel);
    setSending(stop);
    try {
      const frozen = await box.freeze(id);
      await refresh();
      signal.throwIfAborted();
      stop.signal.throwIfAborted();
      let reply: unknown;
      try {
        reply = await api.request(
          "/api/v1/fleet/inspections/offline-submissions",
          { method: "POST", body: frozen.body, signal: stop.signal },
        );
      } catch (error) {
        const state = rejection(
          error instanceof ApiError ? error.status : undefined,
        );
        if (state === "denied") {
          await revoke(frozen.vehicleId);
          return;
        }
        await box.mark(id, state);
        await refresh();
        a.setMessage(t(state));
        return;
      }
      if (!acknowledged(reply, frozen.vehicleId)) {
        a.setMessage(t("pending"));
        return;
      }
      await box.remove(id);
      await refresh();
      setEdit(undefined);
      a.setMessage(t("sent"));
    } finally {
      signal.removeEventListener("abort", cancel);
      setSending(undefined);
    }
  }
  if (edit && row) {
    const frozen = !!row.payload,
      disabled = frozen || a.busy;
    const update = (index: number, patch: Partial<Item>) =>
      setEdit({
        ...edit,
        items: edit.items.map((item, i) =>
          i === index ? { ...item, ...patch } : item,
        ),
      });
    const saved = JSON.stringify(edit) === row.draft,
      valid = !!submission(edit);
    return (
      <>
        <Txt variant="heading">{edit.vehicle}</Txt>
        <Txt>{t(row.state)}</Txt>
        <Txt>{t("safety")}</Txt>
        <Field
          title={t("meter")}
          value={edit.meter}
          editable={!disabled}
          keyboardType="decimal-pad"
          maxLength={13}
          onChangeText={(meter) =>
            setEdit({
              ...edit,
              meter: meterText(meter),
            })
          }
        />
        {edit.items.map((item, i) => (
          <Card key={i}>
            <Field
              title={t("label") + " " + (i + 1)}
              value={item.label}
              editable={!disabled}
              autoCorrect={false}
              maxLength={200}
              onChangeText={(label) => update(i, { label })}
            />
            <Row>
              {(["pass", "fail", "not-applicable"] as const).map((result) => (
                <Button
                  key={result}
                  primary={item.result === result}
                  disabled={disabled}
                  title={(item.result === result ? "✓ " : "") + t(result)}
                  onPress={() => update(i, { result })}
                />
              ))}
            </Row>
            <Field
              title={t("notes")}
              value={item.notes}
              editable={!disabled}
              multiline
              autoCorrect={false}
              maxLength={2000}
              onChangeText={(notes) => update(i, { notes })}
            />
            {!disabled && edit.items.length > 1 && (
              <Button
                title={t("drop")}
                onPress={() =>
                  setEdit({
                    ...edit,
                    items: edit.items.filter((_, j) => j !== i),
                  })
                }
              />
            )}
          </Card>
        ))}
        {!frozen && (
          <>
            <Button
              title={t("add")}
              disabled={a.busy || edit.items.length >= 100}
              onPress={() =>
                setEdit({ ...edit, items: [...edit.items, blank()] })
              }
            />
            <Button
              primary
              title={t("save")}
              disabled={a.busy || saved}
              onPress={() =>
                void a.run(async () => {
                  await box.save(edit);
                  await refresh();
                  a.setMessage(t("draft"));
                })
              }
            />
            {(!saved || !valid) && <Txt>{t("incomplete")}</Txt>}
          </>
        )}
        {offline ? (
          <Txt>{t("offline")}</Txt>
        ) : row.state === "conflict" || row.state === "invalid" ? (
          <Button
            title={t("checkCurrent")}
            disabled={a.busy}
            onPress={() => void a.run(() => checkCurrent(edit.vehicleId))}
          />
        ) : (
          <Button
            primary
            title={frozen ? t("retry") : t("send")}
            disabled={a.busy || !saved || (!valid && !frozen)}
            onPress={() => void a.run(() => send(row.id))}
          />
        )}
        {sending && (
          <Button title={t("cancel")} onPress={() => sending.abort()} />
        )}
        {status}
        <Button
          title={t("back")}
          disabled={a.busy}
          onPress={() => {
            setEdit(undefined);
            a.setMessage("");
          }}
        />
        <Button
          title={t("discard")}
          disabled={a.busy}
          onPress={() =>
            erase(
              t,
              () =>
                void a.run(async () => {
                  await box.remove(row.id);
                  await refresh();
                  setEdit(undefined);
                }),
            )
          }
        />
      </>
    );
  }
  return (
    <>
      <Txt>{t("safety")}</Txt>
      {status}
      {!rows.length && <Txt>{t("empty")}</Txt>}
      {rows.map((r) => (
        <Card key={r.id}>
          <Txt>{(JSON.parse(r.draft) as Draft).vehicle}</Txt>
          <Txt>{t(r.state)}</Txt>
          <Button
            title={t("review")}
            disabled={a.busy}
            onPress={() => {
              setEdit(JSON.parse(r.draft));
              a.setMessage("");
            }}
          />
        </Card>
      ))}
      {offline ? (
        <Txt>{t("offline")}</Txt>
      ) : (
        <Card>
          <Txt variant="heading">{t("prepare")}</Txt>
          <Feedback
            error={vehicles.error}
            loading={!vehicles.error && !vehicles.value}
          />
          {vehicles.value?.items.length === 0 && <Txt>{t("none")}</Txt>}
          {vehicles.value?.items.map((v) => (
            <Button
              key={v.id}
              disabled={a.busy}
              title={v.code + " · " + v.registration}
              onPress={() =>
                void a.run(async () => {
                  signal.throwIfAborted();
                  const grant = await call<Grant>(
                    "fleet/inspections/offline-grants/" +
                      encodeURIComponent(v.id),
                    "POST",
                  );
                  if (
                    grant.vehicleId !== v.id ||
                    !grant.captureGrant ||
                    !Number.isSafeInteger(grant.expectedVehicleRevision)
                  )
                    throw Error("Invalid grant");
                  const draft: Draft = {
                    vehicleId: v.id,
                    expectedVehicleRevision: grant.expectedVehicleRevision,
                    captureGrant: grant.captureGrant,
                    vehicle: v.code + " · " + v.registration,
                    operationId: randomUUID(),
                    meter: "",
                    items: [blank()],
                  };
                  await box.save(draft);
                  await refresh();
                  setEdit(draft);
                })
              }
            />
          ))}
          <Row>
            <Button
              title={t("prev")}
              disabled={a.busy || page === 1}
              onPress={() => setPage(page - 1)}
            />
            <Button
              title={t("next")}
              disabled={
                a.busy || page * 10 >= (vehicles.value?.totalCount ?? 0)
              }
              onPress={() => setPage(page + 1)}
            />
          </Row>
        </Card>
      )}
    </>
  );
}
