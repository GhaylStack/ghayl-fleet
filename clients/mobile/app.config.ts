import type { ExpoConfig } from "expo/config";

const brand = "GhaylFleet";
const slug = brand.toLowerCase().replace(/[^a-z0-9]/g, "");
const defaultId = "com.example." + (/^[a-z]/.test(slug) ? slug : "app" + slug);
function identifier(value: string | undefined) {
  const id = value ?? defaultId;
  if (!/^[a-z][a-z0-9]*(\.[a-z][a-z0-9]*)+$/.test(id))
    throw Error("Invalid mobile application identifier");
  return id;
}
const config: ExpoConfig = {
  name: process.env.MOBILE_APP_NAME || brand,
  slug: slug + "-mobile",
  version: "1.0.0",
  scheme: slug + "mobile",
  userInterfaceStyle: "automatic",
  icon: "./assets/app-icon-dark-1024.png",
  ios: {
    supportsTablet: true,
    bundleIdentifier: identifier(process.env.MOBILE_BUNDLE_ID),
  },
  android: {
    package: identifier(process.env.MOBILE_ANDROID_ID),
    adaptiveIcon: {
      foregroundImage: "./assets/android-adaptive-foreground-432.png",
      backgroundColor: "#081A31",
    },
    ...(process.env.MOBILE_GOOGLE_SERVICES_FILE
      ? { googleServicesFile: process.env.MOBILE_GOOGLE_SERVICES_FILE }
      : {}),
  },
  plugins: [
    "expo-router",
    [
      "expo-secure-store",
      {
        faceIDPermission:
          "Unlock encrypted vehicle inspections / فتح فحوص المركبات المشفرة",
      },
    ],
    ["expo-sqlite", { useSQLCipher: true }],
    "./plugins/with-android-openssl.cjs",
    "expo-font",
    [
      "expo-splash-screen",
      {
        image: "./assets/brand.png",
        imageWidth: 132,
        backgroundColor: "#F8FAFC",
        dark: { backgroundColor: "#0F172A" },
      },
    ],
    ["expo-localization", { supportedLocales: ["ar", "en", "pt"] }],
    [
      "expo-image-picker",
      { cameraPermission: false, microphonePermission: false },
    ],
    "expo-document-picker",
    ...(process.env.EXPO_PUBLIC_PUSH_PROJECT_ID ? ["expo-notifications"] : []),
  ],
  extra: { supportsRTL: true },
};
export default config;
