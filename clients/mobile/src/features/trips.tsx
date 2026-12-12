import { useState } from "react";
import {
  Button,
  Card,
  Feedback,
  Field,
  Row,
  Txt,
  useAction,
  useData,
  useUI,
} from "../ui";
import { call } from "../native";
import { ApiError } from "../session";
import {
  actionFor,
  acceptedTransition,
  meterText,
  statuses,
  tripCommand,
  type Trip,
} from "../tripActions";

const strings = {
  "pending-approval": [
    "Awaiting approval",
    "بانتظار الموافقة",
    "Aguardando aprovação",
  ],
  approved: ["Approved", "معتمدة", "Aprovada"],
  scheduled: ["Scheduled", "مجدولة", "Agendada"],
  "in-progress": ["In progress", "جارية", "Em andamento"],
  completed: ["Completed", "مكتملة", "Concluída"],
  cancelled: ["Cancelled", "ملغاة", "Cancelada"],
  all: ["All trips", "كل الرحلات", "Todas as viagens"],
  search: [
    "Trip reference, title or place",
    "مرجع الرحلة أو عنوانها أو المكان",
    "Referência, título ou local",
  ],
  find: ["Search", "بحث", "Pesquisar"],
  local: [
    "Times in device time zone",
    "الأوقات حسب منطقة الجهاز الزمنية",
    "Horários no fuso do dispositivo",
  ],
  noItems: [
    "No results on this page",
    "لا توجد نتائج في هذه الصفحة",
    "Nenhum resultado nesta página",
  ],
  open: ["Review", "مراجعة", "Revisar"],
  close: ["Close", "إغلاق", "Fechar"],
  vehicle: ["Vehicle", "المركبة", "Veículo"],
  driver: ["Active driver", "السائق النشط", "Motorista ativo"],
  clear: ["No driver selected", "دون تحديد سائق", "Sem motorista selecionado"],
  meter: ["Odometer (km)", "عداد المسافة (كم)", "Odômetro (km)"],
  reading: [
    "Check the reading. It must not decrease.",
    "تحقق من القراءة. يجب ألا تقل عن السابقة.",
    "Confira a leitura. Ela não pode diminuir.",
  ],
  approve: ["Approve trip", "اعتماد الرحلة", "Aprovar viagem"],
  schedule: ["Schedule trip", "جدولة الرحلة", "Agendar viagem"],
  start: ["Start trip", "بدء الرحلة", "Iniciar viagem"],
  complete: ["Complete trip", "إنهاء الرحلة", "Concluir viagem"],
  conflict: [
    "Check the schedule, vehicle readiness and latest reading before trying again.",
    "راجع الجدول وجاهزية المركبة وآخر قراءة قبل إعادة المحاولة.",
    "Revise os horários, as condições e a última leitura antes de tentar novamente.",
  ],
  invalid: [
    "Review the details and check if a driver is required.",
    "راجع البيانات وتحقق من اشتراط تحديد السائق.",
    "Revise os dados e verifique se é necessário um motorista.",
  ],
  uncertain: [
    "Not confirmed. Refresh and check the trip before retrying.",
    "لم يتأكد الحفظ. حدّث الرحلة وتحقق منها قبل إعادة المحاولة.",
    "Sem confirmação. Atualize e verifique a viagem antes de tentar novamente.",
  ],
} as const;
function useWords() {
  const { lang } = useUI();
  return (key: keyof typeof strings) =>
    strings[key][lang === "ar" ? 1 : lang === "pt" ? 2 : 0];
}
type List<T> = { items: T[]; totalCount: number };
type Option = { id: string; name: string };
type Vehicle = {
  id: string;
  code: string;
  registration: string;
  odometerKm: number;
};
const size = 5;
function Pager({
  page,
  count,
  change,
}: {
  page: number;
  count: number;
  change: (page: number) => void;
}) {
  const u = useUI();
  if (page === 1 && count <= size) return null;
  return (
    <Row>
      <Button
        title={u.t("prev")}
        disabled={page === 1}
        onPress={() => change(page - 1)}
      />
      <Txt>{page}</Txt>
      <Button
        title={u.t("next")}
        disabled={page * size >= count}
        onPress={() => change(page + 1)}
      />
    </Row>
  );
}
function Selector({
  kind,
  value,
  choose,
}: {
  kind: "vehicle" | "driver";
  value?: Option;
  choose: (v?: Option) => void;
}) {
  const t = useWords();
  const [page, setPage] = useState(1);
  const [text, setText] = useState(""),
    [query, setQuery] = useState("");
  const [open, setOpen] = useState(!value);
  const path =
    kind === "vehicle" ? "fleet/vehicles?" : "fleet/drivers?status=active&";
  const data = useData<List<Vehicle | Option>>(
    open
      ? path +
          "permission=Permissions.Fleet.Dispatch&pageSize=" +
          size +
          "&page=" +
          page +
          "&search=" +
          encodeURIComponent(query)
      : "",
  );
  function pick(v?: Option) {
    choose(v);
    setOpen(false);
  }
  return (
    <>
      <Button
        title={t(kind) + (value ? " · " + value.name : "")}
        onPress={() => setOpen(!open)}
      />
      {open && (
        <>
          <Field
            title={t(kind)}
            value={text}
            onChangeText={setText}
            maxLength={60}
          />
          <Button
            title={t("find")}
            onPress={() => {
              setPage(1);
              setQuery(text.trim());
            }}
          />
          {kind === "driver" && (
            <Button title={t("clear")} onPress={() => pick()} />
          )}
          <Feedback error={data.error} loading={!data.error && !data.value} />
          {data.value?.items.length === 0 && <Txt>{t("noItems")}</Txt>}
          {data.value?.items.map((item) => {
            const name =
              "registration" in item
                ? item.code + " · " + item.registration
                : item.name;
            return (
              <Button
                key={item.id}
                title={name}
                primary={value?.id === item.id}
                onPress={() => pick({ id: item.id, name })}
              />
            );
          })}
          <Pager
            page={page}
            count={data.value?.totalCount ?? 0}
            change={setPage}
          />
        </>
      )}
    </>
  );
}
function TripDetails({
  trip,
  finish,
}: {
  trip: Trip;
  finish: (message: string) => void;
}) {
  const u = useUI(),
    t = useWords(),
    a = useAction();
  const [vehicle, pickVehicle] = useState<Option>(),
    [driver, pickDriver] = useState<Option>();
  const [meter, setMeter] = useState("");
  const current = useData<Vehicle>(
    trip.vehicleId
      ? "fleet/vehicles/" + encodeURIComponent(trip.vehicleId)
      : "",
  );
  const action = actionFor(trip.status, u.permissions);
  const command = tripCommand(trip, u.permissions, {
    vehicleId: vehicle?.id,
    driverId: driver?.id,
    meter,
  });
  const needsMeter = action === "start" || action === "complete";
  const low =
    needsMeter &&
    meter !== "" &&
    Number(meter) < (current.value?.odometerKm ?? 0);
  async function submit() {
    if (!command || !action || low) return;
    let result: string = t("uncertain");
    try {
      const updated = await call<Trip>(command.path, "POST", command.body);
      if (acceptedTransition(trip, action, updated))
        result =
          u.t("saved") + " · " + trip.reference + " · " + t(updated.status);
    } catch (error) {
      if (error instanceof ApiError) {
        if ([401, 403, 404].includes(error.status)) result = u.t("denied");
        if (error.status === 409) result = t("conflict");
        if ([400, 422].includes(error.status)) result = t("invalid");
      }
    }
    finish(result);
  }
  return (
    <>
      {trip.vehicleId && (
        <Feedback
          error={current.error}
          loading={!current.error && !current.value}
        />
      )}
      {current.value && (
        <Txt>
          {current.value.code} · {current.value.registration} ·{" "}
          {current.value.odometerKm} km
        </Txt>
      )}
      {trip.startOdometerKm != null && (
        <Txt>
          {t("start")} · {trip.startOdometerKm} km
        </Txt>
      )}
      {trip.endOdometerKm != null && (
        <Txt>
          {t("complete")} · {trip.endOdometerKm} km
        </Txt>
      )}
      {!a.busy && action === "schedule" && (
        <>
          <Selector kind="vehicle" value={vehicle} choose={pickVehicle} />
          <Selector kind="driver" value={driver} choose={pickDriver} />
        </>
      )}
      {needsMeter && (
        <>
          <Field
            title={t("meter")}
            keyboardType="decimal-pad"
            maxLength={13}
            editable={!a.busy}
            value={meter}
            onChangeText={(v) => setMeter(meterText(v))}
          />
          {meter !== "" && (!command || low) && <Txt>{t("reading")}</Txt>}
        </>
      )}
      {action && (
        <Button
          primary
          disabled={a.busy || !command || low}
          title={a.busy ? u.t("loading") : t(action)}
          onPress={() => void a.run(submit)}
        />
      )}
      {a.message && <Txt>{a.message}</Txt>}
    </>
  );
}
export function Trips() {
  const u = useUI(),
    t = useWords();
  const [page, setPage] = useState(1),
    [status, setStatus] = useState("");
  const [active, setActive] = useState(""),
    [message, setMessage] = useState("");
  const [text, setText] = useState(""),
    [query, setQuery] = useState("");
  const list = useData<List<Trip>>(
    "fleet/trips?pageSize=" +
      size +
      "&page=" +
      page +
      "&search=" +
      encodeURIComponent(query) +
      "&status=" +
      status,
  );
  function finish(result: string) {
    setActive("");
    setMessage(result);
    u.reload();
  }
  function change(next: number) {
    setPage(next);
    setActive("");
    setMessage("");
  }
  const format = new Intl.DateTimeFormat(u.lang, {
    dateStyle: "medium",
    timeStyle: "short",
  });
  return (
    <>
      <Card>
        <Field
          title={t("search")}
          maxLength={60}
          value={text}
          onChangeText={setText}
        />
        <Row>
          <Button
            title={t("find")}
            primary
            onPress={() => {
              change(1);
              setQuery(text.trim());
            }}
          />
          <Button title={u.t("retry")} onPress={() => finish("")} />
        </Row>
        <Row>
          {(["all", ...statuses] as const).map((s) => {
            const filter = s === "all" ? "" : s;
            return (
              <Button
                key={s}
                title={t(s)}
                primary={filter === status}
                onPress={() => {
                  change(1);
                  setStatus(filter);
                }}
              />
            );
          })}
        </Row>
        <Txt muted>
          {t("local")} · {format.resolvedOptions().timeZone}
        </Txt>
        {!!message && <Txt>{message}</Txt>}
      </Card>
      <Feedback loading={!list.value && !list.error} error={list.error} />
      {list.value?.items.length === 0 && <Txt>{t("noItems")}</Txt>}
      {list.value?.items.map((trip) => (
        <Card key={trip.id}>
          <Txt variant="heading">
            {trip.reference} · {trip.title}
          </Txt>
          <Txt>
            {t(trip.status)} · {trip.origin} {u.rtl ? "←" : "→"}{" "}
            {trip.destination}
          </Txt>
          <Txt muted>
            {format.format(new Date(trip.startUtc))} –{" "}
            {format.format(new Date(trip.endUtc))}
          </Txt>
          <Button
            title={active === trip.id ? t("close") : t("open")}
            onPress={() => {
              setActive(active === trip.id ? "" : trip.id);
              setMessage("");
            }}
          />
          {active === trip.id && (
            <TripDetails key={trip.revision} trip={trip} finish={finish} />
          )}
        </Card>
      ))}
      <Pager page={page} count={list.value?.totalCount ?? 0} change={change} />
    </>
  );
}
