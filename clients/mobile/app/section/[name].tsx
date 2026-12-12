import { Redirect, useLocalSearchParams } from "expo-router";
import { Page, useUI, Txt } from "../../src/ui";
import { Account } from "../../src/features/account";
import { Files } from "../../src/features/files";
import { Inbox } from "../../src/features/inbox";
import { Chats, Conversation } from "../../src/features/chat";
import { Tickets, Ticket } from "../../src/features/tickets";
import { Trips } from "../../src/features/trips";
import { Fleet } from "../../src/features/fleet";
export default function Section() {
  const { name, id } = useLocalSearchParams<{ name: string; id?: string }>(),
    u = useUI();
  if (!u.ready || !u.active) return <Redirect href="/" />;
  const pages = {
    trips: Trips,
    fleet: Fleet,
    tickets: Tickets,
    ticket: Ticket,
    chat: Chats,
    conversation: Conversation,
    inbox: Inbox,
    files: Files,
    account: Account,
  };
  if (!Object.hasOwn(pages, name)) return <Redirect href="/" />;
  const key = name as keyof typeof pages,
    Content = pages[key],
    title =
      key === "ticket" ? "tickets" : key === "conversation" ? "chat" : key;
  const allowed =
    (title !== "trips" || u.can("Fleet.View")) &&
    (title !== "fleet" || (u.can("Fleet.Maintain") && u.can("Fleet.View"))) &&
    (title !== "tickets" || u.can("Tickets.View")) &&
    (title !== "chat" || u.can("Chat.Channels.View")) &&
    (title !== "files" || u.can("Files.Upload")) &&
    (title !== "inbox" || u.can("Notifications.Inbox.View"));
  return (
    <Page title={u.t(title)} back>
      {allowed ? (
        <Content key={u.epoch + key + (id || "")} id={id || ""} />
      ) : (
        <Txt>{u.t("denied")}</Txt>
      )}
    </Page>
  );
}
