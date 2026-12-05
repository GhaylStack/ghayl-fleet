import { useState } from "react";
import { call } from "../native";
import {
  Button,
  Card,
  Feedback,
  Row,
  Txt,
  useAction,
  useData,
  useUI,
} from "../ui";
import { Empty, Pager, Status, open } from "./shared";

type Notice = {
  id: string;
  title: string;
  body?: string;
  readAtUtc?: string;
  link?: string;
};
export function Inbox({ compact = false }: { compact?: boolean; id?: string }) {
  const u = useUI(),
    a = useAction();
  const [unread, setUnread] = useState(false),
    [page, setPage] = useState(1);
  const data = useData<Notice[]>(
    "notifications/?page=" +
      page +
      "&pageSize=" +
      (compact ? 3 : 20) +
      "&unreadOnly=" +
      unread,
  );
  const target = (s?: string) =>
    s?.match(
      /^\/(tickets|chat)\/([\da-f-]{36})(?:\?messageId=[\da-f-]{36})?$/i,
    );
  return (
    <>
      {!compact && (
        <Row>
          <Button
            title={u.t("all")}
            primary={!unread}
            onPress={() => {
              setUnread(false);
              setPage(1);
            }}
          />
          <Button
            primary={unread}
            title={u.t("unread")}
            onPress={() => {
              setUnread(true);
              setPage(1);
            }}
          />
        </Row>
      )}
      <Feedback error={data.error} loading={!data.value && !data.error} />
      <Empty rows={data.value} />
      {data.value?.map((n) => {
        const dest = target(n.link);
        return (
          <Card key={n.id}>
            <Txt muted>{n.readAtUtc ? "" : u.t("unread")}</Txt>
            <Txt>{n.title}</Txt>
            {!!n.body && <Txt muted>{n.body}</Txt>}
            <Row>
              {!n.readAtUtc && u.can("Notifications.Inbox.MarkRead") && (
                <Button
                  expand
                  title={u.t("read")}
                  disabled={a.busy}
                  onPress={() =>
                    void a.run(async () => {
                      await call("notifications/" + n.id + "/read", "POST");
                      u.reload();
                    })
                  }
                />
              )}
              {dest && (
                <Button
                  expand
                  title={u.t("link")}
                  onPress={() =>
                    void a.run(async () => {
                      const ticket = dest[1] === "tickets";
                      await call(
                        (ticket ? "tickets/" : "chat/channels/") + dest[2],
                      );
                      open(ticket ? "ticket" : "conversation", dest[2]);
                    })
                  }
                />
              )}
            </Row>
          </Card>
        );
      })}
      {!compact && (
        <Pager page={page} set={setPage} more={data.value?.length === 20} />
      )}
      <Status text={a.message} />
    </>
  );
}
