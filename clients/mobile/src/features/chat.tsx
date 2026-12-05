import { display } from "../labels";
import { useState, useRef, useEffect } from "react";
import { randomUUID } from "expo-crypto";
import { call, type Asset } from "../native";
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
import { Empty, Pager, Status, open, guid } from "./shared";
import { OpenFile, Picker } from "./files";

type Channel = {
  id: string;
  name?: string;
  type: string;
  unreadCount: number;
  members: { userId: string }[];
};
type Message = {
  id: string;
  body?: string;
  authorUserId: string;
  createdAtUtc: string;
  attachments: { id: string; fileAssetId?: string; originalFileName: string }[];
};
export function Chats() {
  const u = useUI(),
    a = useAction();
  const [people, setPeople] = useState(""),
    [search, setSearch] = useState(""),
    [page, setPage] = useState(1),
    data = useData<Channel[]>("chat/channels?pageSize=20&page=" + page);
  const users = useData<{ items: { id: string; userName: string }[] }>(
    u.can("Users.View") && search
      ? "identity/users/search?PageSize=8&IsActive=true&Search=" +
          encodeURIComponent(search)
      : "",
  );
  return (
    <>
      <Txt muted>{u.t(u.connected ? "online" : "offline")}</Txt>
      {u.can("Chat.Channels.Create") && (
        <>
          {u.can("Users.View") && (
            <>
              <Field
                title={u.t("search")}
                value={search}
                onChangeText={setSearch}
              />
              <Row>
                {users.value?.items.map((x) => (
                  <Button
                    key={x.id}
                    title={x.userName}
                    onPress={() => {
                      setPeople((v) =>
                        Array.from(
                          new Set(v.split(",").filter(Boolean).concat(x.id)),
                        ).join(","),
                      );
                      setSearch("");
                    }}
                  />
                ))}
              </Row>
            </>
          )}
          <Field
            title={u.t("people")}
            value={people}
            onChangeText={setPeople}
          />
          <Button
            title={u.t("newChat")}
            disabled={a.busy || !people.trim()}
            onPress={() =>
              void a.run(async () => {
                const ids = people.split(/[,،]/).map((s) => s.trim());
                if (!ids.every((s) => guid.test(s))) throw Error();
                const id = await call<string>("chat/dms", "POST", {
                  userIds: ids,
                });
                u.reload();
                open("conversation", id);
              })
            }
          />
        </>
      )}
      <Feedback error={data.error} loading={!data.value && !data.error} />
      <Empty rows={data.value} />
      {data.value?.map((v) => (
        <Card key={v.id}>
          <Txt muted>
            {display(u.lang, v.type)} · {u.t("unread")} {v.unreadCount}
          </Txt>
          <Button
            title={v.name || v.members.map((m) => m.userId).join(" · ")}
            onPress={() => open("conversation", v.id)}
          />
        </Card>
      ))}
      <Pager page={page} set={setPage} more={data.value?.length === 20} />
      <Status text={a.message} />
    </>
  );
}
export function Conversation({ id }: { id: string }) {
  const u = useUI(),
    a = useAction(),
    [body, setBody] = useState(""),
    [asset, setAsset] = useState<Asset & { url: string }>(),
    key = useRef(""),
    payload = useRef("");
  const path = "chat/channels/" + encodeURIComponent(id),
    channel = useData<Channel>(path),
    data = useData<Message[]>(path + "/messages?pageSize=50");
  const { join } = u;
  useEffect(() => {
    join(id);
    return () => join(null);
  }, [id, join]);
  return (
    <>
      <Txt variant="heading">{channel.value?.name || u.t("chat")}</Txt>
      <Txt muted>{u.t(u.connected ? "online" : "offline")}</Txt>
      <Feedback
        error={data.error || channel.error}
        loading={!data.value && !data.error}
      />
      {Array.from(new Map((data.value || []).map((m) => [m.id, m])).values())
        .sort((x, y) => x.createdAtUtc.localeCompare(y.createdAtUtc))
        .map((m) => (
          <Card key={m.id}>
            <Txt muted>
              {m.authorUserId} ·{" "}
              {new Date(m.createdAtUtc).toLocaleTimeString(u.lang)}
            </Txt>
            <Txt>{m.body}</Txt>
            {m.attachments
              .filter((v) => v.fileAssetId)
              .map((v) => (
                <OpenFile
                  key={v.id}
                  id={v.fileAssetId!}
                  name={v.originalFileName}
                />
              ))}
          </Card>
        ))}
      {u.can("Chat.Messages.Send") && (
        <Card>
          <Field
            title={u.t("message")}
            value={body}
            onChangeText={setBody}
            multiline
          />
          {u.can("Files.Upload") && (
            <Picker
              owner="ChatChannel"
              id={id}
              done={async (f) => {
                const { url } = await call<{ url: string }>(
                  "files/" + f.id + "/url?inline=true",
                );
                setAsset({ ...f, url });
              }}
            />
          )}
          <Txt muted>{asset?.originalFileName}</Txt>
          <Button
            primary
            title={u.t("send")}
            disabled={a.busy || (!body.trim() && !asset)}
            onPress={() =>
              void a.run(async () => {
                const fingerprint = JSON.stringify([body, asset?.id]);
                if (fingerprint !== payload.current) {
                  key.current = randomUUID();
                  payload.current = fingerprint;
                }
                const attachments = asset
                  ? [
                      {
                        fileAssetId: asset.id,
                        fileName: asset.originalFileName,
                        contentType: asset.contentType,
                        sizeBytes: asset.sizeBytes,
                        url: asset.url,
                      },
                    ]
                  : [];
                await call(
                  path + "/messages",
                  "POST",
                  { body, attachments },
                  { "Idempotency-Key": key.current },
                );
                payload.current = "";
                setBody("");
                setAsset(undefined);
                u.reload();
              })
            }
          />
        </Card>
      )}
      <Status text={a.message} />
    </>
  );
}
