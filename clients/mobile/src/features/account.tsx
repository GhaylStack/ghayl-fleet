import { useState } from "react";
import { router } from "expo-router";
import { api, call } from "../native";
import { Button, Card, Field, Row, Txt, useAction, useUI } from "../ui";
import { type Language } from "../labels";
import { useConfirmSessionChange } from "./fleet";
import { SqlCipherNotice } from "./sqlcipher-notice";
import { Status } from "./shared";

export function Languages() {
  const u = useUI();
  return (
    <Row>
      {(
        [
          ["ar", "العربية"],
          ["en", "English"],
          ["pt", "Português"],
        ] as const
      ).map(([v, text]) => (
        <Button
          key={v}
          primary={u.lang === v}
          title={text}
          onPress={() => u.prefs(v as Language, u.mode)}
        />
      ))}
    </Row>
  );
}
export function Account() {
  const u = useUI(),
    a = useAction();
  const [pw, setPw] = useState(""),
    [next, setNext] = useState(""),
    [confirm, setConfirm] = useState("");
  const confirmChange = useConfirmSessionChange();
  const signout = () =>
    a.run(async () => {
      if (!(await confirmChange(u.t("logout")))) return;
      try {
        await api.logout();
      } finally {
        router.replace("/");
      }
    });
  return (
    <>
      <Card>
        <Txt variant="heading">
          {[u.profile.firstName, u.profile.lastName]
            .filter(Boolean)
            .join(" ") || u.profile.userName}
        </Txt>
        <Txt>{u.profile.email}</Txt>
      </Card>
      <Txt>{u.t("language")}</Txt>
      <Languages />
      <Txt>{u.t("theme")}</Txt>
      <Row>
        {(["system", "light", "dark"] as const).map((v) => (
          <Button
            key={v}
            primary={u.mode === v}
            title={u.t(v)}
            onPress={() => u.prefs(u.lang, v)}
          />
        ))}
      </Row>
      <Card>
        <Field
          title={u.t("password")}
          value={pw}
          onChangeText={setPw}
          secureTextEntry
        />
        <Field
          title={u.t("newPassword")}
          value={next}
          onChangeText={setNext}
          secureTextEntry
        />
        <Field
          title={u.t("confirm")}
          value={confirm}
          onChangeText={setConfirm}
          secureTextEntry
        />
        <Button
          title={u.t("change")}
          disabled={a.busy || !pw || !next || confirm !== next}
          onPress={() =>
            void a.run(async () => {
              if (!(await confirmChange(u.t("change")))) return;
              await call("identity/change-password", "POST", {
                password: pw,
                newPassword: next,
                confirmNewPassword: confirm,
              });
              try {
                await api.logout();
              } finally {
                router.replace("/");
              }
            })
          }
        />
      </Card>
      {!!process.env.EXPO_PUBLIC_PUSH_PROJECT_ID && (
        <Button
          title={u.t("push")}
          onPress={() =>
            void a.run(async () => {
              const n = await import("expo-notifications");
              await n.setNotificationChannelAsync("default", {
                name: u.t("inbox"),
                importance: n.AndroidImportance.DEFAULT,
              });
              const grant = await n.requestPermissionsAsync();
              if (!grant.granted) throw Error();
              const token = await n.getExpoPushTokenAsync({
                projectId: process.env.EXPO_PUBLIC_PUSH_PROJECT_ID,
              });
              await api.bindDevice(token.data);
              a.setMessage(u.t("saved"));
            })
          }
        />
      )}
      <Txt muted>{u.t("eraseWarning")}</Txt>
      <Row>
        <Button title={u.t("switchTenant")} onPress={() => void signout()} />
        <Button title={u.t("logout")} onPress={() => void signout()} />
      </Row>
      <Status text={a.message} />
      <SqlCipherNotice />
    </>
  );
}
