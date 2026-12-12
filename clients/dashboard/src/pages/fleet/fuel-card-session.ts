import { useLayoutEffect, useRef, useState } from "react";
import { useTranslation } from "react-i18next";
import { decodeJwt } from "@/auth/jwt";
import { tokenStore } from "@/auth/token-store";
import { useAuth } from "@/auth/use-auth";
import { apiFetch, ApiRequestError } from "@/lib/api-client";
import { useFleet } from "./context";
export function useText() {
  const { i18n } = useTranslation("fleet");
  return (en: string, ar: string) => (i18n.language.startsWith("ar") ? ar : en);
}
export function useRequest() {
  const { tenant, can } = useFleet();
  const { user, impersonation } = useAuth();
  const active = useRef<AbortController | null>(null);
  const [busy, setBusy] = useState(false);
  useLayoutEffect(() => () => active.current?.abort(), []);
  function current() {
    const c = decodeJwt(tokenStore.getAccessToken());
    return (
      !!user &&
      !impersonation &&
      can("Manage") &&
      !!c &&
      !c.act_sub &&
      c.sub === user.id &&
      c.tenant === tenant &&
      tokenStore.getTenant() === tenant
    );
  }
  async function run<T>(
    operation: (
      post: (
        path: "validate" | "import" | "pending" | "reviewed" | "history" | "review" | "decisions",
        body: string,
      ) => Promise<unknown>,
    ) => Promise<T>,
    ok: (value: T) => void,
    fail: (status: number) => void,
  ) {
    if (active.current) return;
    const ctrl = new AbortController();
    active.current = ctrl;
    setBusy(true);
    try {
      if (!current()) return fail(403);
      const result = await operation((path, body) => {
        if (!current() || ctrl.signal.aborted) throw Error();
        return apiFetch<unknown>("/api/v1/fleet/fuel-cards/" + path, {
          method: "POST",
          body,
          signal: ctrl.signal,
          cache: "no-store",
          redirect: "error",
          referrerPolicy: "no-referrer",
        });
      });
      if (!ctrl.signal.aborted) {
        if (current()) ok(result);
        else fail(403);
      }
    } catch (e) {
      if (!ctrl.signal.aborted)
        fail(
          current() && e instanceof ApiRequestError
            ? e.status
            : current()
              ? 0
              : 403,
        );
    } finally {
      if (!ctrl.signal.aborted) {
        active.current = null;
        setBusy(false);
      }
    }
  }
  return { busy, run };
}
export function failure(status: number, t: (en: string, ar: string) => string) {
  if (status === 409)
    return t(
      "The data changed or conflicts with another record. Start a fresh review.",
      "تغيّرت البيانات أو تعارضت مع سجل آخر. ابدأ مراجعة جديدة.",
    );
  if ([401, 403, 404].includes(status))
    return t(
      "Access or records are unavailable. Check your workspace and permissions.",
      "تعذّر الوصول إلى السجلات. تحقّق من مساحة العمل والصلاحيات.",
    );
  return t(
    "The request could not be verified. Check the records before trying again.",
    "تعذّر التحقق من نتيجة الطلب. راجع السجلات قبل المحاولة مجددًا.",
  );
}
