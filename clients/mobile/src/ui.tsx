import { Image } from "expo-image";
import { StatusBar } from "expo-status-bar";
import React, {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useRef,
  useState,
} from "react";
import {
  ActivityIndicator,
  AppState,
  Pressable,
  ScrollView,
  Text,
  TextInput,
  View,
  useColorScheme,
  useWindowDimensions,
  type TextInputProps,
} from "react-native";
import { SafeAreaView } from "react-native-safe-area-context";
import { useFonts } from "expo-font";
import { getLocales } from "expo-localization";
import * as Store from "expo-secure-store";
import { HubConnectionBuilder, LogLevel } from "@microsoft/signalr";
import { router } from "expo-router";
import { api, call } from "./native";
import { canInspect } from "./inspectionQueue";
import { hasLocalInspections, purgeInspections } from "./inspectionStore";
import { ApiError } from "./session";
import { label, type Label, type Language } from "./labels";
type Mode = "system" | "dark" | "light";
type Profile = {
  id?: string;
  firstName?: string;
  lastName?: string;
  email?: string;
  userName?: string;
};
type Palette = { primary?: string; background?: string; surface?: string };
type Branding = {
  lightPalette: Palette;
  darkPalette: Palette;
  brandAssets: { logoUrl?: string; logoDarkUrl?: string };
};
const localLanguage = (): Language => {
  const code = getLocales()[0]?.languageCode;
  return code === "ar" || code === "pt" ? code : "en";
};
function useStateModel() {
  const [lang, setLang] = useState<Language>(localLanguage),
    [mode, setMode] = useState<Mode>("system"),
    [epoch, bump] = useState(0);
  const [ready, setReady] = useState(false),
    [failure, setFailure] = useState(false),
    [profile, setProfile] = useState<Profile>({}),
    [permissions, setPermissions] = useState<string[]>([]),
    [brand, setBrand] = useState<Branding>();
  const [revision, tick] = useState(0),
    [connected, setConnected] = useState(false);
  const channel = useRef<string | null>(null),
    hub = useRef<ReturnType<HubConnectionBuilder["build"]> | null>(null);
  const reload = useCallback(() => tick((i) => i + 1), []);
  const hardware = useColorScheme(),
    dark = mode === "system" ? hardware === "dark" : mode === "dark";
  const startup = useCallback(
    () =>
      api
        .restore()
        .then(
          () => setFailure(false),
          () => setFailure(true),
        )
        .finally(() => setReady(true)),
    [],
  );
  useEffect(() => {
    api.changed = () => {
      setPermissions([]);
      setProfile({});
      setBrand(undefined);
      bump((i) => i + 1);
    };
    void startup();
    void Store.getItemAsync("mobile.prefs")
      .then((v) => {
        if (v) {
          const p = JSON.parse(v);
          if (["ar", "en", "pt"].includes(p.lang)) setLang(p.lang);
          if (["system", "light", "dark"].includes(p.mode)) setMode(p.mode);
        }
      })
      .catch(() => {});
    return () => {
      api.changed = () => {};
    };
  }, [startup]);
  useEffect(() => {
    api.setLanguage(lang);
  }, [lang]);
  useEffect(() => {
    if (!api.active) return;
    const signal = api.signal;
    async function details() {
      try {
        const [person, rights] = await Promise.all([
          call<Profile>("identity/profile"),
          call<string[]>("identity/permissions"),
        ]);
        if (signal.aborted) return;
        setProfile(person);
        setPermissions(rights);
        // Only an authoritative permissions response can revoke offline access.
        // A failed request must never erase unsent work.
        if (
          !canInspect(rights) &&
          (await hasLocalInspections()) &&
          !signal.aborted
        ) {
          await purgeInspections();
        }
        if (rights.includes("Permissions.Tenants.ViewTheme")) {
          const theme = await call<Branding>("tenants/theme");
          if (!signal.aborted) setBrand(theme);
        }
      } catch {
        if (!signal.aborted) {
          setBrand(undefined);
          setPermissions([]);
        }
      }
    }
    void details();
    const connection = new HubConnectionBuilder()
      .withUrl(api.origin + "/api/v1/realtime/hub", {
        accessTokenFactory: () => api.access(),
      })
      .configureLogging(LogLevel.None)
      .withAutomaticReconnect()
      .build();
    hub.current = connection;
    let disposed = false;
    let retry: ReturnType<typeof setTimeout> | undefined;
    const joined = async () => {
      if (disposed) return;
      setConnected(true);
      if (channel.current)
        await connection.invoke("JoinChannel", channel.current).catch(() => {});
      reload();
    };
    const start = async () => {
      if (
        disposed ||
        AppState.currentState === "background" ||
        connection.state !== "Disconnected"
      )
        return;
      try {
        await connection.start();
        await joined();
      } catch {
        if (!disposed) {
          clearTimeout(retry);
          retry = setTimeout(() => void start(), 5000);
        }
      }
    };
    for (const e of [
      "NotificationCreated",
      "ChatMessageCreated",
      "ChatMessageEdited",
      "ChatMessageDeleted",
      "ChatChannelAdded",
      "ChatChannelRemoved",
      "ChatChannelMemberRemoved",
    ])
      connection.on(e, reload);
    connection.onreconnecting(() => setConnected(false));
    connection.onreconnected(joined);
    connection.onclose(() => {
      if (!disposed) {
        setConnected(false);
        clearTimeout(retry);
        retry = setTimeout(() => void start(), 3000);
      }
    });
    void start();
    const listener = AppState.addEventListener("change", (state) => {
      if (state === "active") {
        void api
          .access(true)
          .then(() => {
            void details();
            reload();
            void start();
          })
          .catch(() => {});
      } else {
        void connection.stop();
      }
    });
    return () => {
      disposed = true;
      channel.current = null;
      clearTimeout(retry);
      listener.remove();
      hub.current = null;
      setConnected(false);
      void connection.stop().catch(() => {});
    };
  }, [epoch, reload]);
  const join = useCallback((id: string | null) => {
    const previous = channel.current;
    channel.current = id;
    const h = hub.current;
    if (h?.state === "Connected") {
      if (previous) void h.invoke("LeaveChannel", previous).catch(() => {});
      if (id) void h.invoke("JoinChannel", id).catch(() => {});
    }
  }, []);
  const prefs = (l: Language, m: Mode) => {
    setLang(l);
    setMode(m);
    void Store.setItemAsync(
      "mobile.prefs",
      JSON.stringify({ lang: l, mode: m }),
    );
  };
  const chosen = dark ? brand?.darkPalette : brand?.lightPalette;
  const color = (v: string | undefined, f: string) =>
    v && /^#[0-9a-f]{6}$/i.test(v) ? v : f;
  const logoPath =
    (dark ? brand?.brandAssets.logoDarkUrl : null) ||
    brand?.brandAssets.logoUrl;
  let logo: string | undefined;
  if (logoPath) {
    try {
      const u = new URL(logoPath, api.origin);
      if (u.origin === api.origin && !u.username && !u.password) logo = u.href;
    } catch {}
  }
  const t = (k: Label) => label(lang, k);
  return {
    lang,
    mode,
    prefs,
    dark,
    rtl: lang === "ar",
    epoch,
    revision,
    connected,
    join,
    reload,
    profile,
    permissions,
    ready,
    failure,
    startup,
    active: api.active,
    t,
    logo,
    can: (p: string) => permissions.includes("Permissions." + p),
    bg: color(chosen?.background, dark ? "#071827" : "#F8FAFC"),
    card: color(chosen?.surface, dark ? "#182438" : "#FFFFFF"),
    accent: color(chosen?.primary, dark ? "#45DDE4" : "#146B9D"),
    ink: dark ? "#F3F6FA" : "#17243A",
    muted: dark ? "#B6C2D3" : "#475569",
  };
}
const textStyles = {
  body: { fontFamily: "Tajawal", fontSize: 17 },
  label: { fontFamily: "Tajawal", fontSize: 15 },
  heading: { fontFamily: "TajawalBold", fontSize: 22 },
  title: { fontFamily: "TajawalBold", fontSize: 27 },
} as const;

const navigationIcons = {
  tickets: require("../assets/navigation/tickets.svg"),
  inbox: require("../assets/navigation/inbox.svg"),
  files: require("../assets/navigation/files.svg"),
  chat: require("../assets/navigation/chat.svg"),
  account: require("../assets/navigation/account.svg"),
  back: require("../assets/navigation/back.svg"),
} as const;

const Context = createContext<ReturnType<typeof useStateModel> | null>(null);
export function Provider({ children }: { children: React.ReactNode }) {
  const ctx = useStateModel();
  const [loaded, error] = useFonts({
    Tajawal: require("../assets/Tajawal-Regular.ttf"),
    TajawalBold: require("../assets/Tajawal-Bold.ttf"),
  });
  return (
    <Context.Provider value={ctx}>
      {loaded || error ? children : <ActivityIndicator />}
    </Context.Provider>
  );
}
export const useUI = () => useContext(Context)!;
export function Txt({
  children,
  variant = "body",
  muted = false,
}: {
  children: React.ReactNode;
  variant?: keyof typeof textStyles;
  muted?: boolean;
}) {
  const u = useUI();
  return (
    <Text
      accessibilityRole={
        variant === "heading" || variant === "title" ? "header" : undefined
      }
      style={{
        ...textStyles[variant],
        color: muted ? u.muted : u.ink,
        textAlign: "start",
        alignSelf: "stretch",
        writingDirection: u.rtl ? "rtl" : "ltr",
      }}
    >
      {children}
    </Text>
  );
}
export function Button({
  title,
  onPress,
  disabled,
  primary,
  icon,
  expand,
}: {
  title: string;
  onPress: () => void;
  disabled?: boolean;
  primary?: boolean;
  expand?: boolean;
  icon?: keyof typeof navigationIcons;
}) {
  const u = useUI();
  return (
    <Pressable
      accessibilityRole="button"
      accessibilityLabel={title}
      accessibilityState={{ disabled: !!disabled }}
      disabled={disabled}
      onPress={onPress}
      style={({ pressed }) => ({
        minHeight: 48,
        minWidth: 48,
        ...(expand && { flexGrow: 1, flexBasis: 144 }),
        flexDirection: "row",
        alignItems: "center",
        gap: 8,
        paddingHorizontal: 16,
        paddingVertical: 10,
        borderRadius: 12,
        justifyContent: "center",
        backgroundColor: primary ? u.accent : u.card,
        opacity: disabled || pressed ? 0.65 : 1,
        borderColor: primary ? u.accent : u.muted,
        borderWidth: primary ? 0 : 0.6,
      })}
    >
      {icon && (
        <Image
          source={navigationIcons[icon]}
          accessible={false}
          tintColor={u.ink}
          style={{
            width: 18,
            height: 18,
            transform: [{ scaleX: icon === "back" && u.rtl ? -1 : 1 }],
          }}
        />
      )}
      <Text
        style={{
          flexShrink: 1,
          fontFamily: "TajawalBold",
          fontSize: 17,
          textAlign: "center",
          color: primary
            ? parseInt(u.accent.slice(1, 3), 16) * 299 +
                parseInt(u.accent.slice(3, 5), 16) * 587 +
                parseInt(u.accent.slice(5), 16) * 114 >
              150000
              ? "#071827"
              : "#FFFFFF"
            : u.ink,
        }}
      >
        {title}
      </Text>
    </Pressable>
  );
}
export function Field({ title, ...props }: TextInputProps & { title: string }) {
  const u = useUI();
  return (
    <View style={{ gap: 3 }}>
      <Txt muted variant="label">
        {title}
      </Txt>
      <TextInput
        {...props}
        accessibilityLabel={title}
        placeholderTextColor={u.muted}
        autoCapitalize="none"
        style={{
          fontFamily: "Tajawal",
          fontSize: 18,
          minHeight: 48,
          paddingHorizontal: 12,
          paddingVertical: 8,
          borderWidth: 1,
          borderColor: u.muted,
          borderRadius: 10,
          backgroundColor: u.card,
          color: u.ink,
          textAlign: "start",
        }}
      />
    </View>
  );
}
export function Row({ children }: { children: React.ReactNode }) {
  return (
    <View
      style={{
        flexDirection: "row",
        gap: 8,
        flexWrap: "wrap",
        alignItems: "center",
      }}
    >
      {children}
    </View>
  );
}
export function Card({ children }: { children: React.ReactNode }) {
  const u = useUI();
  return (
    <View
      style={{
        backgroundColor: u.card,
        borderRadius: 16,
        padding: 16,
        gap: 8,
        borderWidth: 1,
        borderColor: u.dark ? "#334155" : "#DCE8EE",
      }}
    >
      {children}
    </View>
  );
}
export function Page({
  title,
  children,
  back = false,
}: {
  title: string;
  children: React.ReactNode;
  back?: boolean;
}) {
  const u = useUI();
  const wide = useWindowDimensions().width >= 720;
  return (
    <SafeAreaView
      style={{
        flex: 1,
        backgroundColor: u.bg,
        direction: u.rtl ? "rtl" : "ltr",
      }}
    >
      <StatusBar style={u.dark ? "light" : "dark"} />
      <ScrollView
        keyboardShouldPersistTaps="handled"
        contentContainerStyle={{
          width: "100%",
          maxWidth: wide ? 760 : 560,
          alignSelf: "center",
          padding: wide ? 32 : 18,
          gap: 14,
          paddingBottom: 40,
        }}
      >
        <Row>
          <Image
            accessible
            accessibilityLabel={u.logo ? api.tenant : "GhaylFleet"}
            source={u.logo ? { uri: u.logo } : require("../assets/brand.png")}
            style={{ width: 44, height: 44 }}
            contentFit="contain"
            cachePolicy="none"
          />
          <View style={{ flex: 1 }}>
            <Txt muted>{api.tenant || "GhaylFleet"}</Txt>
          </View>
          {back && (
            <Button
              title={u.t("back")}
              icon="back"
              onPress={() =>
                router.canGoBack() ? router.back() : router.replace("/")
              }
            />
          )}
        </Row>
        <Txt variant="title">{title}</Txt>
        {children}
      </ScrollView>
    </SafeAreaView>
  );
}
export function useAction() {
  const u = useUI();
  const [busy, setBusy] = useState(false),
    [message, setMessage] = useState("");
  const lock = useRef(false);
  const run = async (fn: () => Promise<unknown>) => {
    if (lock.current) return;
    lock.current = true;
    setBusy(true);
    setMessage("");
    try {
      await fn();
    } catch (e) {
      setMessage(
        u.t(
          e instanceof ApiError && [401, 403, 404].includes(e.status)
            ? "denied"
            : "error",
        ),
      );
    } finally {
      setBusy(false);
      lock.current = false;
    }
  };
  return { run, busy, message, setMessage };
}
export function useData<T>(path: string) {
  const { revision, epoch } = useUI(),
    key = String(epoch) + ":" + path;
  const [result, setResult] = useState<{
    key: string;
    value?: T;
    error: boolean;
  }>();
  useEffect(() => {
    let live = true;
    if (path)
      void call<T>(path)
        .then((value) => {
          if (live) setResult({ key, value, error: false });
        })
        .catch(() => {
          if (live) setResult({ key, error: true });
        });
    return () => {
      live = false;
    };
  }, [path, key, revision]);
  return result?.key === key ? result : { value: undefined, error: false };
}
export function Feedback({
  error,
  loading,
}: {
  error?: boolean;
  loading?: boolean;
}) {
  const u = useUI();
  return error ? (
    <Button title={u.t("retry")} onPress={u.reload} />
  ) : loading ? (
    <ActivityIndicator color={u.accent} />
  ) : null;
}
