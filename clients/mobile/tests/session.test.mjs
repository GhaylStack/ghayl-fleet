import { Buffer } from "node:buffer";
import test from "node:test";
import assert from "node:assert/strict";
import { Session, apiOrigin, ApiError } from "../src/session.ts";

const origin = "https://mobile.example.test";
const expiry = new Date(Date.now() + 3600000).toISOString();
const jwt =
  "header." +
  Buffer.from(
    JSON.stringify({ exp: Math.ceil(Date.now() / 1000) + 3600 }),
  ).toString("base64url") +
  ".signature";
const tokens = {
  accessToken: jwt,
  refreshToken: "first",
  accessTokenExpiresAt: expiry,
  refreshTokenExpiresAt: expiry,
};
const rotated = {
  token: jwt,
  refreshToken: "rotated",
  refreshTokenExpiryTime: expiry,
};
function response(body, status = 200) {
  return new Response(body === undefined ? null : JSON.stringify(body), {
    status,
  });
}
function deferred() {
  let resolve;
  const promise = new Promise((r) => {
    resolve = r;
  });
  return { promise, resolve };
}
function fixture(handler, stored = null) {
  const requests = [];
  let cleaned = 0;
  const session = new Session(
    origin,
    {
      read: async () => stored,
      write: async (s) => {
        stored = s;
      },
    },
    async () => {
      cleaned++;
    },
    async (url, init) => {
      const entry = {
        path: new URL(url).pathname,
        headers: init.headers,
        method: init.method,
        body: init.body ? JSON.parse(init.body) : null,
      };
      requests.push(entry);
      return handler(entry);
    },
  );
  return {
    session,
    requests,
    stored: () => stored,
    cleaned: () => cleaned,
    login: () => session.login("acme", "a@example.test", "dummy"),
  };
}
test("production requires HTTPS and prohibits URL credentials and paths", () => {
  for (const url of [
    "http://localhost",
    "http://example.com",
    "https://u:p@example.com",
    "https://example.com/x",
    "https://example.com?key=1",
  ])
    assert.throws(() => apiOrigin(url, false));
  assert.equal(
    apiOrigin("http://10.0.2.2:15099", true),
    "http://10.0.2.2:15099",
  );
  assert.throws(() => apiOrigin("http://192.168.1.1", true));
});
test("tenant persona header and TOTP reach issue; plaintext password and access JWT never enter the vault", async () => {
  const f = fixture(() => response(tokens));
  await f.session.login("globex", "a@b.test", "dummy", "123456");
  assert.equal(f.requests[0].headers.get("x-ghayl-app"), "dashboard");
  assert.equal(f.requests[0].headers.get("tenant"), "globex");
  assert.equal(f.requests[0].body.twoFactorCode, "123456");
  assert.deepEqual(Object.keys(f.stored()).sort(), [
    "origin",
    "refreshToken",
    "refreshTokenExpiresAt",
    "tenant",
  ]);
});
test("TOTP challenge preserves the stable localized error code and creates no session", async () => {
  const f = fixture(() =>
    response({ code: "Identity.TwoFactorRequired" }, 401),
  );
  await assert.rejects(
    f.login(),
    (e) => e.code === "Identity.TwoFactorRequired",
  );
  assert.equal(f.session.active, false);
});
test("concurrent refresh uses one rotation", async () => {
  const f = fixture((q) =>
    response(q.path.endsWith("issue") ? tokens : rotated),
  );
  await f.login();
  await Promise.all(Array.from({ length: 8 }, () => f.session.access(true)));
  assert.equal(f.requests.filter((x) => x.path.endsWith("refresh")).length, 1);
  assert.equal(f.stored().refreshToken, "rotated");
});
test("cold start binds the origin and tenant and uses the native refresh DTO", async () => {
  const f = fixture(() => response(rotated), {
    origin,
    tenant: "sample",
    refreshToken: "first",
    refreshTokenExpiresAt: expiry,
  });
  await f.session.restore();
  assert.equal(f.requests[0].headers.get("tenant"), "sample");
  assert.equal(f.requests[0].body.token, null);
  assert.equal(await f.session.access(), jwt);
});
test("origin changes invalidate old credentials without sending them", async () => {
  const f = fixture(
    () => {
      throw Error("unexpected");
    },
    {
      origin: "https://old.test",
      tenant: "sample",
      refreshToken: "first",
      refreshTokenExpiresAt: expiry,
    },
  );
  await f.session.restore();
  assert.equal(f.requests.length, 0);
  assert.equal(f.stored(), null);
});
test("expired renewal token clears vault and native cache on startup", async () => {
  const f = fixture(() => response(tokens), {
    origin,
    tenant: "acme",
    refreshToken: "expired",
    refreshTokenExpiresAt: new Date(0).toISOString(),
  });
  await f.session.restore();
  assert.equal(f.cleaned(), 1);
  assert.equal(f.requests.length, 0);
});
test("revoked renewal ends the session", async () => {
  const f = fixture((q) =>
    q.path.endsWith("issue") ? response(tokens) : response({}, 401),
  );
  await f.login();
  await assert.rejects(f.session.access(true), ApiError);
  assert.equal(f.stored(), null);
  assert.equal(f.session.active, false);
});
test("network failure preserves refresh state for reconnect", async () => {
  const f = fixture((q) => {
    if (q.path.endsWith("issue")) return response(tokens);
    throw TypeError("offline");
  });
  await f.login();
  await assert.rejects(f.session.access(true), TypeError);
  assert.equal(f.stored().refreshToken, "first");
});
test("late refresh cannot restore the previous tenant", async () => {
  const entered = deferred(),
    resume = deferred();
  const f = fixture(async (q) => {
    if (q.path.endsWith("issue")) return response(tokens);
    entered.resolve();
    await resume.promise;
    return response(rotated);
  });
  await f.login();
  const old = f.session.access(true);
  await entered.promise;
  await f.session.login("other", "b@example.test", "dummy");
  resume.resolve();
  await assert.rejects(old);
  assert.equal(f.stored().tenant, "other");
  assert.equal(f.stored().refreshToken, "first");
});
test("POST is never replayed after an ambiguous failure", async () => {
  const f = fixture((q) => {
    if (q.path.endsWith("issue")) return response(tokens);
    if (q.path.endsWith("refresh")) return response(rotated);
    return response({}, 401);
  });
  await f.login();
  await assert.rejects(
    f.session.request("/api/v1/tickets", { method: "POST" }),
  );
  assert.equal(f.requests.filter((q) => q.path.endsWith("tickets")).length, 1);
});
test("logout clears locally even when server is offline", async () => {
  const f = fixture((q) => {
    if (q.path.endsWith("issue")) return response(tokens);
    throw TypeError("offline");
  });
  await f.login();
  await assert.rejects(f.session.logout());
  assert.equal(f.stored(), null);
  assert.equal(f.session.active, false);
});
test("hostile API paths cannot carry authorization off origin", async () => {
  const f = fixture(() => response(tokens));
  await f.login();
  await assert.rejects(f.session.request("https://other.test/x"));
  assert.equal(f.requests.length, 1);
});

test("cancelling one submission aborts its transport without clearing the session or replaying it", async () => {
  let posts = 0;
  const started = deferred();
  const session = new Session(
    origin,
    { read: async () => null, write: async () => {} },
    async () => {},
    async (url, init) => {
      if (url.endsWith("/issue")) return response(tokens);
      posts++;
      return new Promise((_, reject) => {
        init.signal.addEventListener("abort", () => reject(Error("cancelled")));
        started.resolve();
      });
    },
  );
  await session.login("a", "a@example.test", "dummy");
  const stop = new AbortController();
  const pending = session.request(
    "/api/v1/fleet/inspections/offline-submissions",
    { method: "POST", signal: stop.signal },
  );
  await started.promise;
  stop.abort();
  await assert.rejects(pending, /cancelled/);
  assert.equal(posts, 1);
  assert.equal(session.active, true);
  assert.equal(session.signal.aborted, false);
});

test("a malformed vault expiry cannot retain a session or send the old token", async () => {
  const f = fixture(() => response(rotated), {
    origin,
    tenant: "a",
    refreshToken: "x",
    refreshTokenExpiresAt: "invalid",
  });
  await f.session.restore();
  assert.equal(f.requests.length, 0);
  assert.equal(f.stored(), null);
  assert.equal(f.cleaned(), 1);
});
test("a repeated authorization failure after renewal purges the session and private cache", async () => {
  const f = fixture((q) =>
    q.path.endsWith("issue")
      ? response(tokens)
      : q.path.endsWith("refresh")
        ? response(rotated)
        : response({}, 401),
  );
  await f.login();
  await assert.rejects(f.session.request("/api/v1/fleet/trips"), ApiError);
  assert.equal(f.session.active, false);
  assert.equal(f.stored(), null);
  assert.equal(f.cleaned(), 2);
});
test("late sign-out cannot erase a newer workspace session", async () => {
  const entered = deferred(),
    resume = deferred();
  const f = fixture(async (q) => {
    if (q.path.endsWith("issue")) return response(tokens);
    entered.resolve();
    await resume.promise;
    return response({});
  });
  await f.login();
  const old = f.session.logout();
  await entered.promise;
  await f.session.login("other", "b@example.test", "dummy");
  resume.resolve();
  await assert.rejects(old, ApiError);
  assert.equal(f.stored().tenant, "other");
  assert.ok(f.session.active);
});
