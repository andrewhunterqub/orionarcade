// Optional sign-in (Firebase Authentication) and per-account game saves (Cloud Firestore).
//
// Nothing here is needed to play: when firebase-config.js has no config, or Firebase can't be loaded,
// players simply stay signed out and progress is kept in their browser.

import { firebaseConfig, signInMethods, mailingList } from "./firebase-config.js";

const SDK = "https://www.gstatic.com/firebasejs/10.14.1";
const EMAIL_KEY = "orion:email-for-sign-in";
const OPT_IN_KEY = "orion:mailing-list-opt-in"; // a ticked box, kept until sign-in finishes (survives the email-link round trip)

// The Orion Design mailing list: an optional, unticked opt-in in the sign-in box. Nothing is sent yet; each choice is
// recorded (mailingList/{uid}) so that, when emails start, subscribers can be imported and asked to confirm first.
const MAILING_LIST_ON = Boolean(mailingList);
const OPT_IN_WORDING =
  "Join the Orion Design mailing list. Occasional emails from Andrew on taking real products from idea to manufacture, " +
  "and new free tools. We're not sending emails yet; we'll ask you to confirm before the first one. No spam, and you can " +
  "unsubscribe any time. [ ] Yes, please add me to the mailing list";
const READY_TIMEOUT_MS = 6000;

export const enabled = Boolean(firebaseConfig?.apiKey && firebaseConfig?.projectId);

let fb = null; // { auth, db, A: auth module, F: firestore module }
let user = null;
const listeners = new Set();

let resolveReady;
/** Resolves with the signed-in user (or null) once the initial sign-in state is known. */
export const ready = new Promise((resolve) => (resolveReady = resolve));

export const currentUser = () => user;

/** Call fn(user) whenever the player signs in or out. Returns an unsubscribe function. */
export function onChange(fn) {
  listeners.add(fn);
  return () => listeners.delete(fn);
}

const PROVIDERS = {
  google: { label: "Google", make: (A) => withParams(new A.GoogleAuthProvider(), { prompt: "select_account" }) },
  facebook: { label: "Facebook", make: (A) => new A.FacebookAuthProvider() },
  microsoft: { label: "Microsoft", make: (A) => withParams(new A.OAuthProvider("microsoft.com"), { prompt: "select_account" }) },
  github: { label: "GitHub", make: (A) => new A.GithubAuthProvider() },
  apple: { label: "Apple", make: (A) => withScopes(new A.OAuthProvider("apple.com"), ["email", "name"]) },
};
const PROVIDER_IDS = {
  "google.com": "google",
  "facebook.com": "facebook",
  "microsoft.com": "microsoft",
  "github.com": "github",
  "apple.com": "apple",
};

function withParams(provider, params) {
  provider.setCustomParameters(params);
  return provider;
}
function withScopes(provider, scopes) {
  for (const s of scopes) provider.addScope(s);
  return provider;
}

function el(tag, props = {}, children = []) {
  const node = Object.assign(document.createElement(tag), props);
  for (const child of [].concat(children)) if (child) node.append(child);
  return node;
}

// ---------------------------------------------------------------------------------------------
// Firebase setup

async function init() {
  const [appMod, A, F] = await Promise.all([
    import(`${SDK}/firebase-app.js`),
    import(`${SDK}/firebase-auth.js`),
    import(`${SDK}/firebase-firestore-lite.js`),
  ]);
  const app = appMod.initializeApp(firebaseConfig);
  fb = { auth: A.getAuth(app), db: F.getFirestore(app), A, F };

  await completeEmailLink().catch((err) => {
    console.error(err);
    openSignIn(errorMessage(err));
  });

  A.onAuthStateChanged(fb.auth, (u) => {
    const changed = (u?.uid || null) !== (user?.uid || null);
    user = u;
    if (user && changed) recordPendingOptIn();
    render();
    resolveReady(user);
    if (changed) for (const fn of listeners) fn(user);
  });
}

if (enabled) {
  init().catch((err) => {
    console.error("Sign-in is unavailable:", err);
    fb = null;
    render();
    resolveReady(null);
  });
  setTimeout(() => resolveReady(user), READY_TIMEOUT_MS);
} else {
  resolveReady(null);
}

async function completeEmailLink() {
  const { auth, A } = fb;
  if (!A.isSignInWithEmailLink(auth, location.href)) return;
  let email = localStorage.getItem(EMAIL_KEY);
  if (!email) email = window.prompt("To finish signing in, please confirm your email address.");
  if (email) {
    await A.signInWithEmailLink(auth, email.trim(), location.href);
    localStorage.removeItem(EMAIL_KEY);
  }
  // Remove the one-time code from the address bar.
  const url = new URL(location.href);
  for (const key of ["apiKey", "oobCode", "mode", "lang", "continueUrl", "tenantId"]) url.searchParams.delete(key);
  history.replaceState(null, "", url);
}

// ---------------------------------------------------------------------------------------------
// Cloud saves: users/{uid}/games/{slug}

function saveDoc(slug) {
  if (!fb || !user) throw new Error("Not signed in");
  return fb.F.doc(fb.db, "users", user.uid, "games", slug);
}

/** The player's saved progress for a game, or null if there isn't any. */
export async function getCloudSave(slug) {
  const snap = await fb.F.getDoc(saveDoc(slug));
  if (!snap.exists()) return null;
  const d = snap.data();
  return { bytes: d.save.toUint8Array(), compressed: Boolean(d.compressed), updatedAt: Number(d.updatedAt) || 0 };
}

export async function putCloudSave(slug, { bytes, compressed, updatedAt }) {
  const { F } = fb;
  await F.setDoc(saveDoc(slug), {
    save: F.Bytes.fromUint8Array(bytes),
    compressed,
    updatedAt,
    format: 1,
    savedAt: F.serverTimestamp(),
  });
}

// ---------------------------------------------------------------------------------------------
// Shared leaderboards: leaderboards/{board}/scores/{uid}. Anyone can read; each signed-in player
// keeps one entry per board, which only ever goes up (see firestore.rules).

const BOARD_ID = /^[a-z0-9][a-z0-9-]{0,80}$/;

function boardScores(board) {
  if (!BOARD_ID.test(board)) throw new Error("Bad leaderboard name");
  return fb.F.collection(fb.db, "leaderboards", board, "scores");
}

/** Submit a score; keeps the player's best. Resolves with { best }. */
export async function submitScore(board, score, detail = "") {
  await ready;
  if (!fb || !user) throw new Error("Not signed in");
  const { F } = fb;
  const ref = F.doc(boardScores(board), user.uid);
  const prev = await F.getDoc(ref);
  const best = prev.exists() ? Number(prev.data().score) || 0 : -1;
  score = Math.max(0, Math.min(10_000_000, Math.floor(Number(score) || 0)));
  if (score <= best) return { best };
  const name = (user.displayName || (user.email || "").split("@")[0] || "Player").slice(0, 24);
  await F.setDoc(ref, { name, score, detail: String(detail).slice(0, 200), at: F.serverTimestamp() });
  return { best: score };
}

/** The top n scores on a board, highest first. Works signed out. */
export async function topScores(board, n = 10) {
  await ready;
  if (!fb) throw new Error("Leaderboards are unavailable");
  const { F } = fb;
  const snap = await F.getDocs(F.query(boardScores(board), F.orderBy("score", "desc"), F.limit(Math.min(50, n))));
  return snap.docs.map((d) => ({ name: String(d.data().name || "Player"), score: Number(d.data().score) || 0, detail: String(d.data().detail || ""), me: Boolean(user && d.id === user.uid) }));
}

// ---------------------------------------------------------------------------------------------
// Shared creations (LOAB: visit and rate other players' bars): shared/{board}/items/{uid}, one per
// player, with ratings in shared/{board}/items/{uid}/ratings/{raterUid}.

function sharedItems(board) {
  if (!BOARD_ID.test(board)) throw new Error("Bad board name");
  return fb.F.collection(fb.db, "shared", board, "items");
}

const cleanText = (v, n) => String(v ?? "").replace(/[\u0000-\u001f]/g, " ").slice(0, n);

/** Share (or replace) the player's creation. */
export async function shareItem(board, { name, data, tags = "" }) {
  await ready;
  if (!fb || !user) throw new Error("Not signed in");
  const { F } = fb;
  data = String(data);
  if (data.length > 200_000) throw new Error("That's too big to share");
  const owner = cleanText(user.displayName || (user.email || "").split("@")[0] || "Player", 24) || "Player";
  await F.setDoc(F.doc(sharedItems(board), user.uid), { name: cleanText(name, 40) || "Untitled", owner, data, tags: cleanText(tags, 80), at: F.serverTimestamp() });
  return { ok: true };
}

/** The most recently shared creations (without their data). */
export async function listShared(board, n = 20) {
  await ready;
  if (!fb) throw new Error("Sharing is unavailable");
  const { F } = fb;
  const snap = await F.getDocs(F.query(sharedItems(board), F.orderBy("at", "desc"), F.limit(Math.min(50, n))));
  return snap.docs.map((d) => {
    const x = d.data();
    return { uid: d.id, name: String(x.name || ""), owner: String(x.owner || ""), tags: String(x.tags || ""), mine: Boolean(user && d.id === user.uid) };
  });
}

/** One creation with its data and average rating. */
export async function getShared(board, uid) {
  await ready;
  if (!fb) throw new Error("Sharing is unavailable");
  const { F } = fb;
  const ref = F.doc(sharedItems(board), String(uid));
  const snap = await F.getDoc(ref);
  if (!snap.exists()) throw new Error("That bar isn't shared any more");
  const ratings = await F.getDocs(F.query(F.collection(ref, "ratings"), F.limit(500)));
  let sum = 0, count = 0, mine = 0;
  ratings.forEach((r) => { const st = Number(r.data().stars) || 0; sum += st; count++; if (user && r.id === user.uid) mine = st; });
  const x = snap.data();
  return { uid: snap.id, name: String(x.name || ""), owner: String(x.owner || ""), tags: String(x.tags || ""), data: String(x.data || ""), avg: count ? sum / count : 0, count, myStars: mine, mine: Boolean(user && snap.id === user.uid) };
}

/** Rate someone else's creation, 1 to 5. */
export async function rateShared(board, uid, stars) {
  await ready;
  if (!fb || !user) throw new Error("Not signed in");
  if (uid === user.uid) throw new Error("You can't rate your own bar");
  const { F } = fb;
  stars = Math.max(1, Math.min(5, Math.round(Number(stars) || 0)));
  await F.setDoc(F.doc(F.collection(F.doc(sharedItems(board), String(uid)), "ratings"), user.uid), { stars, at: F.serverTimestamp() });
  return { ok: true };
}

async function deleteAllCloudSaves() {
  const { F, db } = fb;
  const snap = await F.getDocs(F.collection(db, "users", user.uid, "games"));
  await Promise.all(snap.docs.map((d) => F.deleteDoc(d.ref)));
}

// ---------------------------------------------------------------------------------------------
// Mailing list: mailingList/{uid} = { email, optedIn, wording, source, at }

let mailingListState = null; // null = not known yet, otherwise { optedIn: bool }

function mailingDoc() {
  return fb.F.doc(fb.db, "mailingList", user.uid);
}

async function setMailingList(optedIn, source) {
  if (!fb || !user || !user.email) return false;
  try {
    await fb.F.setDoc(mailingDoc(), {
      email: user.email,
      optedIn,
      wording: OPT_IN_WORDING,
      source: String(source).slice(0, 80),
      at: fb.F.serverTimestamp(),
    });
    mailingListState = { optedIn };
    return true;
  } catch (err) {
    console.error("Couldn't save the mailing-list choice:", err);
    return false;
  }
}

/** After sign-in: if the box was ticked in the sign-in dialog, record the opt-in. */
async function recordPendingOptIn() {
  mailingListState = null;
  if (!MAILING_LIST_ON) return;
  let pending = null;
  try { pending = localStorage.getItem(OPT_IN_KEY); } catch {}
  if (pending) {
    try { localStorage.removeItem(OPT_IN_KEY); } catch {}
    await setMailingList(true, pending);
  } else {
    try {
      const snap = await fb.F.getDoc(mailingDoc());
      mailingListState = { optedIn: snap.exists() && snap.data().optedIn === true };
    } catch {
      mailingListState = { optedIn: false };
    }
  }
  render();
}

function optInSource() {
  const game = new URLSearchParams(location.search).get("game");
  return "sign-in box, " + (game ? `game ${game}` : location.pathname);
}

// ---------------------------------------------------------------------------------------------
// Sign-in actions

function errorMessage(err) {
  switch (err?.code) {
    case "auth/popup-blocked":
      return "Your browser blocked the sign-in window. Allow pop-ups for this site and try again.";
    case "auth/account-exists-with-different-credential":
    case "auth/email-already-in-use":
      return "You've already signed in with this email using a different option. Please use that one.";
    case "auth/unauthorized-domain":
      return "Sign-in isn't set up for this web address yet.";
    case "auth/operation-not-allowed":
      return "That sign-in option isn't available yet.";
    case "auth/network-request-failed":
      return "We couldn't connect. Check your internet connection and try again.";
    case "auth/invalid-email":
      return "That email address doesn't look right.";
    case "auth/invalid-action-code":
    case "auth/expired-action-code":
      return "That sign-in link has expired or was already used. Please request a new one.";
    case "auth/too-many-requests":
      return "Too many attempts. Please wait a moment and try again.";
    default:
      return "Sign-in didn't work. Please try again.";
  }
}

const QUIET_ERRORS = new Set(["auth/popup-closed-by-user", "auth/cancelled-popup-request", "auth/user-cancelled"]);

async function signInWith(key) {
  const { auth, A } = fb;
  setDialogMessage("");
  try {
    await A.signInWithPopup(auth, PROVIDERS[key].make(A));
    dialog?.close();
  } catch (err) {
    if (!QUIET_ERRORS.has(err?.code)) {
      console.error(err);
      setDialogMessage(errorMessage(err), true);
    }
  }
}

async function sendEmailLink(email) {
  const { auth, A } = fb;
  setDialogMessage("Sending…");
  try {
    await A.sendSignInLinkToEmail(auth, email, { url: location.href, handleCodeInApp: true });
    localStorage.setItem(EMAIL_KEY, email);
    setDialogMessage(`We've sent a sign-in link to ${email}. Open it on this device to finish signing in.`);
  } catch (err) {
    console.error(err);
    setDialogMessage(errorMessage(err), true);
  }
}

async function signOutNow() {
  await fb.A.signOut(fb.auth);
}

async function deleteAccount() {
  const ok = window.confirm(
    "Delete your Orion Arcade account and all progress saved to it?\n\n" +
      "Progress stored in this browser isn't affected. This can't be undone.",
  );
  if (!ok) return;
  const { A } = fb;
  const current = user;
  try {
    await deleteAllCloudSaves();
    if (MAILING_LIST_ON) await fb.F.deleteDoc(mailingDoc()).catch(() => {});
    try {
      await A.deleteUser(current);
    } catch (err) {
      if (err?.code !== "auth/requires-recent-login") throw err;
      const key = PROVIDER_IDS[current.providerData[0]?.providerId];
      if (!key) {
        window.alert("For your security, please sign out, sign in again, and then delete your account.");
        return;
      }
      await A.reauthenticateWithPopup(current, PROVIDERS[key].make(A));
      await A.deleteUser(current);
    }
    window.alert("Your account and saved progress have been deleted.");
  } catch (err) {
    console.error(err);
    if (!QUIET_ERRORS.has(err?.code)) window.alert("We couldn't delete your account. Please try again.");
  }
}

// ---------------------------------------------------------------------------------------------
// UI: a "Sign in" button or account menu in the header (#account), and a sign-in dialog.

let dialog = null;
let dialogMessage = null;

function setDialogMessage(text, isError = false) {
  if (!dialogMessage) return;
  dialogMessage.textContent = text;
  dialogMessage.classList.toggle("is-error", isError);
  dialogMessage.hidden = !text;
}

function buildDialog() {
  const buttons = signInMethods
    .filter((key) => PROVIDERS[key])
    .map((key) =>
      el("button", {
        type: "button",
        className: `provider provider-${key}`,
        textContent: `Continue with ${PROVIDERS[key].label}`,
        onclick: () => signInWith(key),
      }),
    );

  let emailForm = null;
  if (signInMethods.includes("email")) {
    const input = el("input", { type: "email", required: true, placeholder: "you@example.com", autocomplete: "email" });
    input.setAttribute("aria-label", "Email address");
    emailForm = el("form", { className: "email-form" }, [
      input,
      el("button", { type: "submit", className: "provider", textContent: "Email me a sign-in link" }),
    ]);
    emailForm.addEventListener("submit", (e) => {
      e.preventDefault();
      sendEmailLink(input.value.trim());
    });
  }

  dialogMessage = el("p", { className: "signin-message", hidden: true });
  dialogMessage.setAttribute("role", "status");

  const close = el("button", { type: "button", className: "dialog-close", textContent: "×", onclick: () => dialog.close() });
  close.setAttribute("aria-label", "Close");

  // The optional, unticked mailing-list box (only when it's switched on in firebase-config.js).
  let optIn = null;
  if (MAILING_LIST_ON) {
    const box = el("input", { type: "checkbox", checked: false });
    box.addEventListener("change", () => {
      try {
        if (box.checked) localStorage.setItem(OPT_IN_KEY, optInSource());
        else localStorage.removeItem(OPT_IN_KEY);
      } catch {}
    });
    optIn = el("div", { className: "signin-optin" }, [
      el("p", { className: "optin-title" }, [el("strong", { textContent: "Join the Orion Design mailing list" })]),
      el("p", {
        className: "signin-fine",
        textContent:
          "Occasional emails from Andrew on taking real products from idea to manufacture, and new free tools. " +
          "We're not sending emails yet; we'll ask you to confirm before the first one. No spam, and you can unsubscribe any time.",
      }),
      el("label", { className: "optin-label" }, [box, " Yes, please add me to the mailing list"]),
    ]);
  }

  const privacy = el("p", { className: "signin-fine" }, [
    "Signing in is optional. ",
    el("a", { href: "privacy.html", textContent: "Privacy" }),
  ]);

  dialog = el("dialog", { className: "signin-dialog" }, [
    close,
    el("h2", { textContent: "Sign in" }),
    el("p", {
      className: "signin-intro",
      textContent: "Save your game progress to your account and pick up where you left off on any device.",
    }),
    el("div", { className: "providers" }, buttons),
    emailForm && buttons.length ? el("div", { className: "divider", textContent: "or" }) : null,
    emailForm,
    optIn,
    dialogMessage,
    privacy,
  ]);
  dialog.setAttribute("aria-label", "Sign in");
  // Clicking the backdrop closes the dialog.
  dialog.addEventListener("click", (e) => {
    if (e.target === dialog) dialog.close();
  });
  document.body.append(dialog);
}

/** Open the sign-in dialog, optionally with a message (e.g. an error). */
export function openSignIn(message = "") {
  if (!enabled || !fb) return;
  if (!dialog) buildDialog();
  // The mailing-list box always starts unticked.
  const box = dialog.querySelector(".signin-optin input");
  if (box) box.checked = false;
  try { localStorage.removeItem(OPT_IN_KEY); } catch {}
  setDialogMessage(message, Boolean(message));
  if (!dialog.open) dialog.showModal();
}

function avatar(u) {
  const initial = (u.displayName || u.email || "?").trim().charAt(0).toUpperCase();
  const fallback = el("span", { className: "avatar", textContent: initial });
  if (!u.photoURL) return fallback;
  const img = el("img", { className: "avatar", src: u.photoURL, alt: "", referrerPolicy: "no-referrer" });
  img.addEventListener("error", () => img.replaceWith(fallback), { once: true });
  return img;
}

/** In the account menu: the player's mailing-list choice, which they can change at any time. */
function mailingListMenu() {
  if (!MAILING_LIST_ON || !user?.email || !mailingListState) return null;
  const on = mailingListState.optedIn;
  return el("div", { className: "menu-optin" }, [
    el("p", { className: "menu-note", textContent: on ? "You're on the Orion Design mailing list." : "Not on the Orion Design mailing list." }),
    el("button", {
      type: "button",
      textContent: on ? "Leave the mailing list" : "Join the mailing list",
      onclick: async () => {
        if (!(await setMailingList(!on, "account menu"))) window.alert("We couldn't save that. Please try again.");
        render();
      },
    }),
  ]);
}

function render() {
  const slot = document.getElementById("account");
  if (!slot) return;
  if (!enabled || !fb) {
    slot.hidden = true;
    return;
  }
  slot.hidden = false;

  if (!user) {
    slot.replaceChildren(el("button", { type: "button", className: "btn", textContent: "Sign in", onclick: () => openSignIn() }));
    return;
  }

  const name = user.displayName || user.email || "Your account";
  const menu = el("details", { className: "account-menu" }, [
    el("summary", {}, [avatar(user), el("span", { className: "account-name", textContent: name.split(" ")[0] })]),
    el("div", { className: "menu" }, [
      el("p", { className: "menu-who" }, [el("strong", { textContent: user.displayName || "Signed in" }), user.email ? el("span", { textContent: user.email }) : null]),
      el("p", { className: "menu-note", textContent: "Your game progress is saved to this account." }),
      mailingListMenu(),
      el("button", { type: "button", textContent: "Sign out", onclick: signOutNow }),
      el("button", { type: "button", className: "danger", textContent: "Delete account", onclick: deleteAccount }),
    ]),
  ]);
  slot.replaceChildren(menu);
}

// Close the account menu when clicking elsewhere.
document.addEventListener("click", (e) => {
  for (const m of document.querySelectorAll(".account-menu[open]")) if (!m.contains(e.target)) m.open = false;
});
