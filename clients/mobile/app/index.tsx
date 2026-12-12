import React, { useState } from "react";
import { router } from "expo-router";
import { ActivityIndicator } from "react-native";
import { api, configured } from "../src/native";
import { ApiError } from "../src/session";
import {
  Page,
  Row,
  Txt,
  Button,
  Field,
  Card,
  useUI,
  useAction,
  useData,
  Feedback,
} from "../src/ui";
import { Fleet, useConfirmSessionChange } from "../src/features/fleet";
import { SqlCipherNotice } from "../src/features/sqlcipher-notice";
import { Languages } from "../src/features/account";
import { Inbox } from "../src/features/inbox";
export default function Index() {
  const u = useUI();
  if (!u.ready)
    return (
      <Page title={u.t("loading")}>
        <ActivityIndicator />
      </Page>
    );
  return u.active ? <Home key={u.epoch} /> : <Login />;
}
function Login() {
  const u = useUI(),
    a = useAction();
  const confirmChange = useConfirmSessionChange();
  const [local, setLocal] = useState(false);
  const [tenant, setTenant] = useState(""),
    [email, setEmail] = useState(""),
    [password, setPassword] = useState(""),
    [otp, setOtp] = useState(""),
    [second, setSecond] = useState(false);
  const go = () =>
    a.run(async () => {
      try {
        if (!(await confirmChange(u.t("signIn")))) return;
        await api.login(tenant, email, password, otp);
      } catch (e) {
        if (
          e instanceof ApiError &&
          ["Identity.TwoFactorRequired", "Identity.TwoFactorInvalid"].includes(
            e.code,
          )
        ) {
          setSecond(true);
          a.setMessage(u.t("code"));
        } else
          a.setMessage(
            u.t(
              e instanceof ApiError && e.status === 401
                ? "invalid"
                : e instanceof ApiError && e.status === 403
                  ? "denied"
                  : "error",
            ),
          );
      }
    });
  if (local && u.failure)
    return (
      <Page title={u.t("fleet")}>
        <Button title={u.t("signIn")} onPress={() => setLocal(false)} />
        <Fleet offline />
      </Page>
    );
  return (
    <Page title={u.t("signIn")}>
      {u.failure && (
        <Card>
          <Button
            title={u.t("fleet")}
            disabled={a.busy}
            onPress={() => setLocal(true)}
          />
          <Txt>{u.t("eraseWarning")}</Txt>
        </Card>
      )}
      <Card>
        <Field title={u.t("tenant")} value={tenant} onChangeText={setTenant} />
        <Field
          title={u.t("email")}
          value={email}
          keyboardType="email-address"
          autoComplete="email"
          onChangeText={setEmail}
        />
        <Field
          title={u.t("password")}
          value={password}
          onChangeText={setPassword}
          secureTextEntry
          autoComplete="current-password"
        />
        {second && (
          <Field
            title={u.t("code")}
            value={otp}
            onChangeText={setOtp}
            keyboardType="number-pad"
            maxLength={8}
          />
        )}
        <Button
          primary
          title={u.t("signIn")}
          disabled={!configured || a.busy || !email || !tenant || !password}
          onPress={go}
        />
        {!!a.message && <Txt>{a.message}</Txt>}
        {!configured && <Txt>{u.t("setup")}</Txt>}
        {u.failure && (
          <Button title={u.t("retry")} onPress={() => void u.startup()} />
        )}
      </Card>
      <Languages />
      <SqlCipherNotice />
    </Page>
  );
}
function Home() {
  const u = useUI();
  const count = useData<number>(
    u.can("Notifications.Inbox.View") ? "notifications/unread-count" : "",
  );
  const tickets = useData<{ totalCount: number }>(
    u.can("Tickets.View") ? "tickets?pageNumber=1&pageSize=1" : "",
  );
  const nav = (name: string) =>
    router.push({ pathname: "/section/[name]", params: { name } });
  return (
    <Page
      title={
        u.t("welcome") +
        (u.profile.firstName ? (u.rtl ? "، " : ", ") + u.profile.firstName : "")
      }
    >
      <Card>
        <Txt muted>{u.t("workspace")}</Txt>
        <Txt variant="heading">{api.tenant}</Txt>
        <Row>
          {u.can("Notifications.Inbox.View") && (
            <Txt>
              {u.t("unread")} · {count.value ?? "—"}
            </Txt>
          )}
          {u.can("Tickets.View") && (
            <Txt>
              {u.t("tickets")} · {tickets.value?.totalCount ?? "—"}
            </Txt>
          )}
        </Row>
      </Card>
      <Row>
        {u.can("Fleet.View") && (
          <Button
            primary
            expand
            title={u.t("trips")}
            onPress={() => nav("trips")}
          />
        )}
        {u.can("Fleet.View") && u.can("Fleet.Maintain") && (
          <Button title={u.t("fleet")} onPress={() => nav("fleet")} />
        )}
        {(["tickets", "inbox", "files", "chat", "account"] as const)
          .filter((k) =>
            k === "tickets"
              ? u.can("Tickets.View")
              : k === "chat"
                ? u.can("Chat.Channels.View")
                : k === "files"
                  ? u.can("Files.Upload")
                  : k === "inbox"
                    ? u.can("Notifications.Inbox.View")
                    : true,
          )
          .map((k) => (
            <Button key={k} icon={k} title={u.t(k)} onPress={() => nav(k)} />
          ))}
      </Row>
      {u.can("Notifications.Inbox.View") && (
        <>
          <Txt variant="heading">{u.t("latest")}</Txt>
          <Inbox compact />
        </>
      )}
      <Feedback error={count.error} />
    </Page>
  );
}
