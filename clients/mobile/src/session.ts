export type Tokens = {
  accessToken: string;
  refreshToken: string;
  accessTokenExpiresAt: string;
  refreshTokenExpiresAt: string;
};
export type Stored = {
  origin: string;
  tenant: string;
  refreshToken: string;
  refreshTokenExpiresAt: string;
};
export type Vault = {
  read(): Promise<Stored | null>;
  write(record: Stored | null): Promise<void>;
};
export class ApiError extends Error {
  status: number;
  code: string;
  constructor(status: number, code = "") {
    super(code || "Request failed");
    this.status = status;
    this.code = code;
  }
}
export function apiOrigin(raw: string, development: boolean) {
  const url = new URL(raw);
  if (
    url.username ||
    url.password ||
    url.pathname !== "/" ||
    url.search ||
    url.hash ||
    !(
      url.protocol === "https:" ||
      (development &&
        url.protocol === "http:" &&
        ["127.0.0.1", "localhost", "10.0.2.2", "[::1]"].includes(url.hostname))
    )
  )
    throw Error("Invalid API origin");
  return url.origin;
}
export class Session {
  readonly origin: string;
  private vault: Vault;
  private transport: typeof fetch;
  private cleanup: () => Promise<void>;
  private pending = Promise.resolve();
  private rotating?: Promise<Tokens>;
  private tokens?: Tokens;
  private controller = new AbortController();
  private epoch = 0;
  tenant = "";
  language = "en";
  changed: () => void = () => {};
  constructor(
    origin: string,
    vault: Vault,
    cleanup: () => Promise<void>,
    transport = fetch,
  ) {
    this.origin = origin;
    this.vault = vault;
    this.transport = transport;
    this.cleanup = cleanup;
  }
  setLanguage(language: string) {
    this.language = language;
  }
  get signal() {
    return this.controller.signal;
  }
  get active() {
    return !!this.tokens;
  }
  private persist(value: Stored | null) {
    this.pending = this.pending
      .catch(() => {})
      .then(() => this.vault.write(value));
    return this.pending;
  }
  private async accept(tokens: Tokens, epoch: number) {
    if (epoch !== this.epoch) throw new ApiError(401);
    if (
      !tokens.accessToken ||
      !tokens.refreshToken ||
      !(Date.parse(tokens.accessTokenExpiresAt) > Date.now()) ||
      !(Date.parse(tokens.refreshTokenExpiresAt) > Date.now())
    )
      throw new ApiError(401);
    await this.persist({
      origin: this.origin,
      tenant: this.tenant,
      refreshToken: tokens.refreshToken,
      refreshTokenExpiresAt: tokens.refreshTokenExpiresAt,
    });
    if (epoch !== this.epoch) throw new ApiError(401);
    this.tokens = tokens;
    return tokens;
  }
  private async send<T>(
    path: string,
    options: RequestInit,
    token?: string,
  ): Promise<T> {
    if (!path.startsWith("/api/v1/") || path.includes("\\"))
      throw Error("Invalid API path");
    const headers = new Headers(options.headers);
    headers.set("tenant", this.tenant);
    headers.set("Accept-Language", this.language);
    if (options.body) headers.set("Content-Type", "application/json");
    if (token) headers.set("Authorization", "Bearer " + token);
    const signal = this.signal;
    const request = new AbortController();
    const abort = () => request.abort();
    signal.addEventListener("abort", abort);
    options.signal?.addEventListener("abort", abort);
    if (options.signal?.aborted) abort();
    const deadline = setTimeout(abort, 20000);
    let response: Response, text: string;
    try {
      response = await this.transport(this.origin + path, {
        ...options,
        signal: request.signal,
        headers,
        redirect: "error",
      });
      text = await response.text();
    } finally {
      clearTimeout(deadline);
      signal.removeEventListener("abort", abort);
      options.signal?.removeEventListener("abort", abort);
    }
    if (signal.aborted) throw new ApiError(401);
    options.signal?.throwIfAborted();
    let data;
    try {
      data = text ? JSON.parse(text) : undefined;
    } catch {
      data = text;
    }
    if (!response.ok) throw new ApiError(response.status, data?.code);
    return data as T;
  }
  async login(
    tenant: string,
    email: string,
    password: string,
    twoFactorCode?: string,
  ) {
    const clearing = this.clear();
    const epoch = this.epoch;
    await clearing;
    if (epoch !== this.epoch) throw new ApiError(401);
    this.tenant = tenant.trim();
    const tokens = await this.send<Tokens>("/api/v1/identity/token/issue", {
      method: "POST",
      headers: { "x-ghayl-app": "dashboard" },
      body: JSON.stringify({
        email: email.trim(),
        password,
        twoFactorCode: twoFactorCode || undefined,
      }),
    });
    await this.accept(tokens, epoch);
    this.changed();
  }
  async restore() {
    const epoch = this.epoch;
    const stored = await this.vault.read();
    if (epoch !== this.epoch) return;
    if (!stored) {
      await this.cleanup();
      return;
    }
    if (
      stored.origin !== this.origin ||
      !stored.tenant?.trim() ||
      !stored.refreshToken ||
      !(Date.parse(stored.refreshTokenExpiresAt) > Date.now())
    ) {
      await this.clear();
      return;
    }
    this.tenant = stored.tenant;
    await this.rotate(stored.refreshToken);
    this.changed();
  }
  private rotate(refreshToken = this.tokens?.refreshToken): Promise<Tokens> {
    if (this.rotating) return this.rotating;
    if (!refreshToken) return Promise.reject(new ApiError(401));
    const epoch = this.epoch;
    const flight = this.send<{
      token: string;
      refreshToken: string;
      refreshTokenExpiryTime: string;
    }>("/api/v1/identity/token/refresh", {
      method: "POST",
      body: JSON.stringify({
        token: this.tokens?.accessToken ?? null,
        refreshToken,
      }),
    })
      .then((value) => {
        const jwt = value.token
          .split(".")[1]
          .replace(/-/g, "+")
          .replace(/_/g, "/");
        const expiry = Number(JSON.parse(atob(jwt)).exp) * 1000;
        return this.accept(
          {
            accessToken: value.token,
            refreshToken: value.refreshToken,
            accessTokenExpiresAt: new Date(expiry).toISOString(),
            refreshTokenExpiresAt: value.refreshTokenExpiryTime,
          },
          epoch,
        );
      })
      .catch(async (error) => {
        if (
          epoch === this.epoch &&
          error instanceof ApiError &&
          [400, 401, 403].includes(error.status)
        )
          await this.clear();
        throw error;
      })
      .finally(() => {
        if (this.rotating === flight) this.rotating = undefined;
      });
    this.rotating = flight;
    return flight;
  }
  async access(force = false) {
    if (!this.tokens) throw new ApiError(401);
    if (
      force ||
      Date.parse(this.tokens.accessTokenExpiresAt) < Date.now() + 30000
    )
      return (await this.rotate()).accessToken;
    return this.tokens.accessToken;
  }
  async request<T>(path: string, options: RequestInit = {}): Promise<T> {
    const epoch = this.epoch;
    const token = await this.access();
    if (epoch !== this.epoch) throw new ApiError(401);
    try {
      return await this.send<T>(path, options, token);
    } catch (error) {
      if (
        epoch !== this.epoch ||
        !(error instanceof ApiError) ||
        error.status !== 401
      )
        throw error;
      const fresh = await this.access(this.tokens?.accessToken === token);
      if (epoch !== this.epoch || (options.method && options.method !== "GET"))
        throw error;
      try {
        return await this.send<T>(path, options, fresh);
      } catch (retry) {
        if (
          epoch === this.epoch &&
          retry instanceof ApiError &&
          retry.status === 401
        )
          await this.clear();
        throw retry;
      }
    }
  }
  async bindDevice(expoToken: string) {
    const epoch = this.epoch,
      access = await this.access();
    if (epoch !== this.epoch) throw new ApiError(401);
    await this.send(
      "/api/v1/identity/mobile-device",
      {
        method: "PUT",
        body: JSON.stringify({
          refreshToken: this.tokens?.refreshToken,
          expoToken,
        }),
      },
      access,
    );
  }
  async logout() {
    const epoch = this.epoch;
    try {
      if (this.tokens) {
        const token = await this.access();
        if (epoch !== this.epoch) return;
        await this.send(
          "/api/v1/identity/mobile-session/logout",
          {
            method: "POST",
            body: JSON.stringify({ refreshToken: this.tokens?.refreshToken }),
          },
          token,
        );
      }
    } finally {
      if (epoch === this.epoch) await this.clear();
    }
  }
  async clear() {
    this.epoch++;
    this.controller.abort();
    this.controller = new AbortController();
    this.rotating = undefined;
    this.tokens = undefined;
    this.tenant = "";
    this.changed();
    await Promise.all([this.persist(null), this.cleanup()]);
  }
}
