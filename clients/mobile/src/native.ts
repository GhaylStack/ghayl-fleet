import { Platform } from "react-native";
import { Image } from "expo-image";
import { File } from "expo-file-system";
import { fetch as nativeFetch } from "expo/fetch";
import * as SecureStore from "expo-secure-store";
import * as FS from "expo-file-system/legacy";
import * as Picker from "expo-document-picker";
import * as Photos from "expo-image-picker";
import { randomUUID } from "expo-crypto";
import { apiOrigin, Session, type Stored } from "./session";

import {
  sessionKey as key,
  purgeInspections,
  type LocalSession,
} from "./inspectionStore";
const cache = FS.cacheDirectory + "mobile-private/";

const options = {
  keychainAccessible: SecureStore.WHEN_UNLOCKED_THIS_DEVICE_ONLY,
};
const raw = process.env.EXPO_PUBLIC_API_URL;
export const configured = !!raw;
export const api = new Session(
  apiOrigin(raw || "https://unconfigured.invalid", __DEV__),
  {
    async read() {
      const s = await SecureStore.getItemAsync(key);
      return s ? (JSON.parse(s) as Stored) : null;
    },
    async write(value) {
      if (value) {
        const raw = await SecureStore.getItemAsync(key);
        const previous: LocalSession | null = raw ? JSON.parse(raw) : null;
        const session = previous?.session ?? randomUUID();
        await SecureStore.setItemAsync(
          key,
          JSON.stringify({ ...value, session }),
          options,
        );
      } else await SecureStore.deleteItemAsync(key);
    },
  },
  async () => {
    const directories = [
      cache,
      FS.cacheDirectory + "DocumentPicker/",
      FS.cacheDirectory + "ImagePicker/",
    ];
    await Promise.all([
      purgeInspections(),
      ...directories.map((directory) =>
        FS.deleteAsync(directory, { idempotent: true }),
      ),
      Image.clearMemoryCache(),
      Image.clearDiskCache(),
    ]);
  },
);
export const call = <T>(
  path: string,
  method = "GET",
  data?: unknown,
  headers?: Record<string, string>,
) =>
  api.request<T>("/api/v1/" + path, {
    method,
    headers,
    body: data === undefined ? undefined : JSON.stringify(data),
  });
export type Asset = {
  id: string;
  originalFileName: string;
  contentType: string;
  sizeBytes: number;
  status: string;
};
function trustedTransfer(raw: string) {
  const url = new URL(raw, api.origin);
  apiOrigin(url.origin, __DEV__);
  if (url.username || url.password) throw Error("Invalid transfer URL");
  return url.href;
}
export async function upload(
  ownerType: string,
  ownerId: string | null,
  photo: boolean,
) {
  const signal = api.signal;
  let uri: string,
    name: string,
    type: string,
    size: number | undefined,
    temporary = false;
  if (photo) {
    const picked = await Photos.launchImageLibraryAsync({
      mediaTypes: ["images"],
      quality: 1,
    });
    if (picked.canceled) return;
    const image = picked.assets[0];
    uri = image.uri;
    name = image.fileName || "image.jpg";
    type = image.mimeType || "image/jpeg";
    size = image.fileSize;
    temporary = !!FS.cacheDirectory && uri.startsWith(FS.cacheDirectory);
  } else {
    const picked = await Picker.getDocumentAsync({
      copyToCacheDirectory: Platform.OS !== "android",
    });
    if (picked.canceled) return;
    const file = picked.assets[0];
    uri = file.uri;
    name = file.name;
    type = file.mimeType || "application/octet-stream";
    size = file.size;
    temporary = !!FS.cacheDirectory && uri.startsWith(FS.cacheDirectory);
  }
  try {
    signal.throwIfAborted();
    if (size === undefined) {
      const info = await FS.getInfoAsync(uri);
      if (!info.exists) throw Error("File unavailable");
      size = info.size;
    }
    const signed = await call<{
      fileAssetId: string;
      uploadUrl: string;
      requiredHeaders: Record<string, string>;
    }>("files/upload-url", "POST", {
      ownerType,
      ownerId,
      fileName: name,
      contentType: type,
      sizeBytes: size,
      visibility: "Private",
      category: type.startsWith("image/") ? "Image" : "Document",
    });
    signal.throwIfAborted();
    // Android document providers grant read access to a content URI. Keep that
    // grant and stream the selected file without making another private copy.
    const response = await nativeFetch(trustedTransfer(signed.uploadUrl), {
      method: "PUT",
      headers: signed.requiredHeaders,
      body: new File(uri),
      signal,
      redirect: "error",
    });
    if (!response.ok)
      throw new Error("Storage rejected the upload: " + response.status);
    signal.throwIfAborted();
    return await call<Asset>(
      "files/" + signed.fileAssetId + "/finalize",
      "POST",
    );
  } finally {
    if (temporary) await FS.deleteAsync(uri, { idempotent: true });
  }
}
export async function preview(id: string) {
  const signal = api.signal;
  const asset = await call<Asset>("files/" + encodeURIComponent(id));
  if (asset.status !== "Available") throw new Error("File unavailable");
  const signed = await call<{ url: string }>(
    "files/" + encodeURIComponent(id) + "/url?inline=true",
  );
  signal.throwIfAborted();
  await FS.makeDirectoryAsync(cache, { intermediates: true });
  const ext = /\.([a-z0-9]{1,8})$/i.exec(asset.originalFileName)?.[1] || "bin";
  const destination = cache + randomUUID() + "." + ext;
  const transfer = FS.createDownloadResumable(
    trustedTransfer(signed.url),
    destination,
  );
  const stop = () => {
    void transfer.cancelAsync().catch(() => {});
  };
  signal.addEventListener("abort", stop);
  try {
    signal.throwIfAborted();
    const result = await transfer.downloadAsync();
    signal.throwIfAborted();
    if (!result || result.status !== 200) throw Error("Download failed");
    return {
      uri: destination,
      type: asset.contentType,
      name: asset.originalFileName,
    };
  } catch (error) {
    await FS.deleteAsync(destination, { idempotent: true });
    throw error;
  } finally {
    signal.removeEventListener("abort", stop);
  }
}
