// Run only against a disposable, seeded acceptance API. The test temporarily enrolls TOTP.
import assert from "node:assert/strict";
import { Buffer } from "node:buffer";
import { createHmac, randomUUID } from "node:crypto";
import { Session, ApiError, apiOrigin } from "../src/session.ts";
import process from "node:process";

const origin = apiOrigin(process.env.MOBILE_FIXTURE_API || "", true);
if (
  !["127.0.0.1", "localhost"].includes(new URL(origin).hostname) ||
  process.env.MOBILE_FIXTURE_DISPOSABLE !== "1"
)
  throw Error("A disposable local API fixture is required");
const password = process.env.MOBILE_FIXTURE_PASSWORD;
assert.ok(password);
const tenant = process.env.MOBILE_FIXTURE_TENANT || "globex",
  otherTenant = process.env.MOBILE_FIXTURE_OTHER_TENANT || "acme";
const email = "admin@" + tenant + ".com";
const scope = () =>
  new Session(
    origin,
    { read: async () => null, write: async () => {} },
    async () => {},
  );
const mobile = scope(),
  other = scope();
const request = (s, path, method = "GET", data, headers = {}) =>
  s.request("/api/v1/" + path, {
    method,
    headers,
    body: data === undefined ? undefined : JSON.stringify(data),
  });
function totp(secret) {
  const letters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
  const bits = secret
    .toUpperCase()
    .replace(/[^A-Z2-7]/g, "")
    .split("")
    .map((c) => letters.indexOf(c).toString(2).padStart(5, "0"))
    .join("");
  const key = Buffer.from(
    (bits.match(/.{8}/g) || []).map((byte) => parseInt(byte, 2)),
  );
  const counter = Buffer.alloc(8);
  counter.writeBigUInt64BE(BigInt(Math.floor(Date.now() / 30000)));
  const hash = createHmac("sha1", key).update(counter).digest(),
    off = hash.at(-1) & 15;
  return String((hash.readUInt32BE(off) & 0x7fffffff) % 1000000).padStart(
    6,
    "0",
  );
}
let enrolled = false;
try {
  await mobile.login(tenant, email, password);
  const profile = await request(mobile, "identity/profile");
  assert.ok(profile.id);
  const second = scope(),
    enrollment = await request(mobile, "identity/2fa/enroll", "POST");
  await request(mobile, "identity/2fa/verify", "POST", {
    code: totp(enrollment.sharedKey),
  });
  enrolled = true;
  await assert.rejects(
    second.login(tenant, email, password),
    (e) => e.status === 401 && e.code === "Identity.TwoFactorRequired",
  );
  await second.login(tenant, email, password, totp(enrollment.sharedKey));
  assert.equal((await request(second, "identity/profile")).id, profile.id);
  await request(second, "identity/2fa/disable", "POST", {
    currentPassword: password,
  });
  enrolled = false;
  await second.logout();
  await mobile.login(tenant, email, password);
  await Promise.all([mobile.access(true), mobile.access(true)]);
  console.log("PASS native sign-in, TOTP challenge, valid TOTP, rotation");
  await other.login(otherTenant, "admin@" + otherTenant + ".com", password);
  const title = "Mobile fixture " + randomUUID();
  const ticket = await request(mobile, "tickets", "POST", {
    title,
    description: "Synthetic",
    priority: "High",
  });
  assert.equal((await request(mobile, "tickets/" + ticket)).priority, "High");
  await request(mobile, "tickets/" + ticket, "PUT", {
    title: title + " updated",
    description: "Synthetic",
    priority: "Low",
  });
  assert.equal((await request(mobile, "tickets/" + ticket)).priority, "Low");
  await assert.rejects(request(other, "tickets/" + ticket), (e) =>
    [403, 404].includes(e.status),
  );
  console.log("PASS ticket create, update and cross-tenant denial");
  const bytes = Buffer.from("Synthetic mobile attachment\n");
  async function attach(ownerType, ownerId) {
    const signed = await request(mobile, "files/upload-url", "POST", {
      ownerType,
      ownerId,
      visibility: "Private",
      category: "Document",
      fileName: "mobile.txt",
      contentType: "text/plain",
      sizeBytes: bytes.length,
    });
    const put = await fetch(signed.uploadUrl, {
      method: "PUT",
      headers: signed.requiredHeaders,
      body: bytes,
    });
    assert.ok(put.ok, "storage PUT " + put.status);
    const asset = await request(
      mobile,
      "files/" + signed.fileAssetId + "/finalize",
      "POST",
    );
    const url = await request(mobile, "files/" + asset.id + "/url?inline=true");
    assert.equal(await (await fetch(url.url)).text(), bytes.toString());
    return asset;
  }
  const a = await attach("Ticket", ticket);
  await request(mobile, "tickets/" + ticket + "/comments", "POST", {
    body: "file-asset:" + a.id,
  });
  assert.ok(
    (await request(mobile, "tickets/" + ticket + "/comments")).some(
      (c) => c.body === "file-asset:" + a.id,
    ),
  );
  await assert.rejects(request(other, "files/" + a.id + "/url"), (e) =>
    [403, 404].includes(e.status),
  );
  await assert.rejects(
    request(mobile, "files/upload-url", "POST", {
      ownerType: "Ticket",
      ownerId: ticket,
      visibility: "Public",
      category: "Document",
      fileName: "bad.txt",
      contentType: "text/plain",
      sizeBytes: 12,
    }),
    (e) => [400, 403].includes(e.status),
  );
  console.log(
    "PASS signed upload, finalize, byte-accurate download, private ticket attachment and tenant boundaries",
  );
  const channel = await request(mobile, "chat/channels", "POST", {
    name: "mobile-" + randomUUID().slice(0, 8),
    isPrivate: true,
  });
  const file = await attach("ChatChannel", channel),
    data = {
      body: "Synthetic message",
      attachments: [
        {
          fileAssetId: file.id,
          url: (await request(mobile, "files/" + file.id + "/url?inline=true"))
            .url,
          fileName: file.originalFileName,
          contentType: file.contentType,
          sizeBytes: file.sizeBytes,
        },
      ],
    };
  const key = { "Idempotency-Key": randomUUID() },
    route = "chat/channels/" + channel + "/messages";
  await request(mobile, route, "POST", data, key);
  await request(mobile, route, "POST", data, key);
  assert.equal(
    (await request(mobile, route)).filter((item) => item.body === data.body)
      .length,
    1,
  );
  await assert.rejects(request(other, route), (e) =>
    [403, 404].includes(e.status),
  );
  console.log(
    "PASS channel attachment, idempotent replay and channel isolation",
  );
  const users = (
    await request(mobile, "identity/users/search?PageSize=8&IsActive=true")
  ).items.filter((p) => p.id !== profile.id);
  while (users.length < 2) {
    const userName = "mobile-" + randomUUID().slice(0, 8);
    const created = await request(mobile, "identity/register", "POST", {
      userName,
      firstName: "Synthetic",
      lastName: "Participant",
      email: userName + "@example.test",
      password,
      confirmPassword: password,
    });
    users.push({ id: created.userId, userName });
  }
  for (const ids of [[users[0].id], [users[0].id, users[1].id]]) {
    const dm = await request(mobile, "chat/dms", "POST", { userIds: ids });
    assert.equal(
      (await request(mobile, "chat/channels/" + dm)).type,
      ids.length === 1 ? "DirectMessage" : "GroupMessage",
    );
  }
  assert.ok(
    Array.isArray(await request(mobile, "notifications/?unreadOnly=true")),
  );
  const before = await request(mobile, "notifications/unread-count");
  assert.ok(Number.isInteger(before));
  console.log("PASS direct and group conversation, inbox and unread count");
  const stored = [];
  const revoke = new Session(
    origin,
    {
      read: async () => null,
      write: async (s) => {
        if (s) stored.push(s);
      },
    },
    async () => {},
  );
  await revoke.login(tenant, email, password);
  await revoke.logout();
  const expired = new Session(
    origin,
    { read: async () => stored.at(-1), write: async () => {} },
    async () => {},
  );
  await assert.rejects(expired.restore(), ApiError);
  assert.equal(expired.active, false);
  console.log("PASS remote logout and rejected restore");
} finally {
  if (enrolled)
    await request(mobile, "identity/2fa/disable", "POST", {
      currentPassword: password,
    });
  await Promise.allSettled([mobile.logout(), other.logout()]);
}
