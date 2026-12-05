import { useRef, useState } from "react";
import { randomUUID } from "expo-crypto";
import { call } from "../native";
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
import { display, type Label } from "../labels";
import { Empty, Pager, Status, open, guid } from "./shared";
import { Picker, OpenFile } from "./files";

type TicketDto = {
  id: string;
  number: string;
  title: string;
  description?: string;
  priority: string;
  status: string;
  sla?: { targets: { kind: string; dueAtUtc: string; status: string }[] };
};
type Comment = { id: string; body: string; createdAtUtc: string };
// A lost response can follow a committed mutation. Keep the server's replay
// key for that intent until a successful response reaches this screen.
function useTicketWrites() {
  const pending = useRef(new Map<string, string>());
  return async <T,>(path: string, method: string, body?: unknown) => {
    const fingerprint = JSON.stringify([method, path, body]);
    const key = pending.current.get(fingerprint) ?? randomUUID();
    pending.current.set(fingerprint, key);
    const result = await call<T>(path, method, body, {
      "Idempotency-Key": key,
    });
    pending.current.delete(fingerprint);
    return result;
  };
}
const priorities = ["Low", "Medium", "High", "Critical"];
function Choice({
  items,
  value,
  set,
}: {
  items: string[];
  value: string;
  set: (s: string) => void;
}) {
  const u = useUI();
  return (
    <Row>
      {items.map((v) => (
        <Button
          key={v}
          primary={v === value}
          title={display(u.lang, v)}
          onPress={() => set(v)}
        />
      ))}
    </Row>
  );
}
export function Tickets() {
  const u = useUI(),
    a = useAction();
  const [page, setPage] = useState(1),
    [search, setSearch] = useState(""),
    [status, setStatus] = useState("All"),
    [adding, add] = useState(false),
    [title, setTitle] = useState(""),
    [desc, setDesc] = useState(""),
    [priority, setPriority] = useState("Medium");
  const write = useTicketWrites();
  const query = new URLSearchParams({
    pageNumber: String(page),
    pageSize: "20",
    search,
  });
  if (status !== "All") query.set("status", status);
  const data = useData<{ items: TicketDto[]; hasNext: boolean }>(
    "tickets?" + query,
  );
  return (
    <>
      <Field
        title={u.t("search")}
        value={search}
        onChangeText={(v) => {
          setSearch(v);
          setPage(1);
        }}
      />
      <Choice
        items={["All", "Open", "InProgress", "Resolved", "Closed"]}
        value={status}
        set={(v) => {
          setStatus(v);
          setPage(1);
        }}
      />
      {u.can("Tickets.Create") && (
        <Button title={u.t("add")} onPress={() => add(!adding)} />
      )}
      {adding && (
        <Card>
          <Field title={u.t("title")} value={title} onChangeText={setTitle} />
          <Field
            title={u.t("description")}
            value={desc}
            onChangeText={setDesc}
            multiline
          />
          <Choice items={priorities} value={priority} set={setPriority} />
          <Button
            primary
            title={u.t("add")}
            disabled={!title.trim() || a.busy}
            onPress={() =>
              void a.run(async () => {
                const data = { title, description: desc, priority };
                const id = await write<string>("tickets", "POST", data);
                setTitle("");
                add(false);
                u.reload();
                open("ticket", id);
              })
            }
          />
        </Card>
      )}
      <Status text={a.message} />
      <Feedback error={data.error} loading={!data.value && !data.error} />
      {data.value?.items.map((v) => (
        <Card key={v.id}>
          <Txt muted>
            {v.number} · {display(u.lang, v.status)} ·{" "}
            {display(u.lang, v.priority)}
          </Txt>
          <Button title={v.title} onPress={() => open("ticket", v.id)} />
        </Card>
      ))}
      <Empty rows={data.value?.items} />
      <Pager page={page} set={setPage} more={!!data.value?.hasNext} />
    </>
  );
}
const attachmentPrefix = "file-asset:";
export function Ticket({ id }: { id: string }) {
  const write = useTicketWrites();
  const u = useUI(),
    a = useAction();
  const path = "tickets/" + encodeURIComponent(id);
  const detail = useData<TicketDto>(path),
    comments = useData<Comment[]>(path + "/comments"),
    v = detail.value;
  const [body, setBody] = useState(""),
    [assignee, setAssignee] = useState(""),
    [editing, edit] = useState(false),
    [title, setTitle] = useState(""),
    [desc, setDesc] = useState(""),
    [priority, setPriority] = useState("Medium");
  const mutate = (suffix: string, payload?: unknown) =>
    a.run(async () => {
      await write(path + suffix, "POST", payload);
      setBody("");
      u.reload();
    });
  if (!v) return <Feedback error={detail.error} loading={!detail.error} />;
  return (
    <>
      <Card>
        <Txt muted>
          {v.number} · {display(u.lang, v.status)} ·{" "}
          {display(u.lang, v.priority)}
        </Txt>
        <Txt variant="heading">{v.title}</Txt>
        <Txt>{v.description}</Txt>
        {v.sla?.targets.map((t) => (
          <Txt key={t.kind}>
            {display(u.lang, t.kind)} · {display(u.lang, t.status)} ·{" "}
            {new Date(t.dueAtUtc).toLocaleString(u.lang)}
          </Txt>
        ))}
      </Card>
      <Row>
        {(["Resolve", "Reopen", "Close"] as const)
          .filter(
            (k) =>
              u.can("Tickets." + k) &&
              (k === "Resolve"
                ? ["Open", "InProgress"].includes(v.status)
                : k === "Close"
                  ? v.status === "Resolved"
                  : ["Closed", "Resolved"].includes(v.status)),
          )
          .map((k) => (
            <Button
              key={k}
              title={u.t(k.toLowerCase() as Label)}
              disabled={a.busy}
              onPress={() =>
                void mutate(
                  "/" + k.toLowerCase(),
                  k === "Resolve" ? { resolutionNote: null } : undefined,
                )
              }
            />
          ))}
      </Row>
      {u.can("Tickets.Update") && (
        <Button
          title={u.t("update")}
          onPress={() => {
            setTitle(v.title);
            setDesc(v.description || "");
            setPriority(v.priority);
            edit(!editing);
          }}
        />
      )}
      {editing && (
        <Card>
          <Field title={u.t("title")} value={title} onChangeText={setTitle} />
          <Field
            title={u.t("description")}
            value={desc}
            onChangeText={setDesc}
          />
          <Choice items={priorities} value={priority} set={setPriority} />
          <Button
            title={u.t("update")}
            disabled={a.busy || !title.trim()}
            onPress={() =>
              void a.run(async () => {
                await write(path, "PUT", {
                  title,
                  description: desc,
                  priority,
                });
                edit(false);
                u.reload();
              })
            }
          />
        </Card>
      )}
      {u.can("Tickets.Assign") && (
        <Card>
          <Field
            title={u.t("assignee")}
            value={assignee}
            onChangeText={setAssignee}
          />
          <Button
            title={u.t("assign")}
            disabled={a.busy || !guid.test(assignee)}
            onPress={() => void mutate("/assign", { assigneeUserId: assignee })}
          />
        </Card>
      )}
      <Txt variant="heading">{u.t("comments")}</Txt>
      <Feedback error={comments.error} />
      {comments.value?.map((c) => (
        <Card key={c.id}>
          <Txt muted>{new Date(c.createdAtUtc).toLocaleString(u.lang)}</Txt>
          {c.body.startsWith(attachmentPrefix) &&
          guid.test(c.body.slice(attachmentPrefix.length)) ? (
            <OpenFile id={c.body.slice(attachmentPrefix.length)} />
          ) : (
            <Txt>{c.body}</Txt>
          )}
        </Card>
      ))}
      {u.can("Tickets.Comment") && (
        <Card>
          <Field
            title={u.t("message")}
            value={body}
            onChangeText={setBody}
            multiline
          />
          <Button
            title={u.t("send")}
            disabled={a.busy || !body.trim()}
            onPress={() => void mutate("/comments", { body })}
          />
          {u.can("Files.Upload") && (
            <Picker
              owner="Ticket"
              id={id}
              done={async (asset) => {
                await write(path + "/comments", "POST", {
                  body: attachmentPrefix + asset.id,
                });
                u.reload();
              }}
            />
          )}
        </Card>
      )}
      <Status text={a.message} />
    </>
  );
}
