/**
 * Playtest invites: tick "Invite" on a sign-up row in the form's response Sheet, and the person is added to the
 * Firebase App Distribution tester group and sent the latest build (Firebase emails them the invite).
 *
 * Lives in the Sheet: Extensions → Apps Script. Setup steps: README.md next to this file.
 * Fill in CONFIG below in your pasted copy. This repo is public, so the copy here keeps placeholders.
 */
var CONFIG = {
  PROJECT_ID: "YOUR_FIREBASE_PROJECT_ID",        // Project settings → General → Project ID
  PROJECT_NUMBER: "YOUR_FIREBASE_PROJECT_NUMBER", // the same page, "Project number"
  APP_ID: "YOUR_ANDROID_APP_ID",                  // the same page, Your apps → Android → App ID (1:...:android:...)
  GROUP: "playtest",                              // App Distribution group alias
  AUTO_INVITE: false,  // true = invite every new sign-up as it arrives, no ticking
  SKIP_IPHONE: true,   // never invite someone whose phone answer mentions iPhone/iOS (the build is Android only)
  MAX_INVITES: 0       // AUTO_INVITE stops after this many invited rows; 0 = no cap
};

var INVITE_HEADER = "Invite";
var STATUS_HEADER = "Invite status";
var API = "https://firebaseappdistribution.googleapis.com/v1/";

// ---------------------------------------------------------------- menu and setup

function onOpen() {
  SpreadsheetApp.getUi().createMenu("Playtest")
    .addItem("Set up (run once)", "setup")
    .addItem("Test the Firebase connection", "testConnection")
    .addItem("Invite all ticked rows now", "inviteTicked")
    .addToUi();
}

/** Adds the Invite and status columns, checkboxes, and the edit + form triggers. Safe to run again. */
function setup() {
  checkConfig_();
  var sheet = responseSheet_();
  var cols = columns_(sheet, true);
  var rows = Math.max(sheet.getMaxRows() - 1, 1);
  sheet.getRange(2, cols.invite, rows, 1).insertCheckboxes();
  sheet.setColumnWidth(cols.status, 260);

  var id = SpreadsheetApp.getActive().getId();
  ScriptApp.getProjectTriggers().forEach(function (t) {
    if (t.getHandlerFunction() === "handleEdit" || t.getHandlerFunction() === "handleSubmit") ScriptApp.deleteTrigger(t);
  });
  ScriptApp.newTrigger("handleEdit").forSpreadsheet(id).onEdit().create();
  ScriptApp.newTrigger("handleSubmit").forSpreadsheet(id).onFormSubmit().create();
  SpreadsheetApp.getActive().toast("Ready. Tick Invite on a row to send that person the build.", "Playtest", 8);
}

/** Read-only: finds the latest release and the group, so setup problems show before anyone is invited. */
function testConnection() {
  checkConfig_();
  try {
    var release = latestRelease_();
    var group = call_("get", "projects/" + CONFIG.PROJECT_NUMBER + "/groups/" + CONFIG.GROUP);
    SpreadsheetApp.getUi().alert("Connected.\n\nLatest build: " + (release ? release.displayVersion : "none yet") +
      "\nGroup: " + group.displayName + " (" + (group.testerCount || 0) + " testers)");
  } catch (e) {
    SpreadsheetApp.getUi().alert("Couldn't reach Firebase:\n\n" + e.message);
  }
}

// ---------------------------------------------------------------- triggers

/** Installable edit trigger: a ticked Invite box invites that row. */
function handleEdit(e) {
  if (!e || !e.range) return;
  var sheet = e.range.getSheet();
  if (sheet.getName() !== responseSheet_().getName()) return;
  var cols = columns_(sheet, false);
  if (!cols.invite || e.range.getColumn() !== cols.invite || e.range.getNumColumns() !== 1) return;
  var first = e.range.getRow(), count = e.range.getNumRows();
  for (var r = first; r < first + count; r++) {
    if (r >= 2 && sheet.getRange(r, cols.invite).getValue() === true) inviteRow_(sheet, r, cols);
  }
}

/** Installable form trigger: gives the new row a checkbox, and invites it at once in AUTO_INVITE mode. */
function handleSubmit(e) {
  if (!e || !e.range) return;
  var sheet = e.range.getSheet();
  var cols = columns_(sheet, false);
  if (!cols.invite) return;
  var row = e.range.getRow();
  sheet.getRange(row, cols.invite).insertCheckboxes();
  if (!CONFIG.AUTO_INVITE) return;
  if (CONFIG.MAX_INVITES > 0 && invitedCount_(sheet, cols) >= CONFIG.MAX_INVITES) {
    sheet.getRange(row, cols.status).setValue("Waiting: invite cap of " + CONFIG.MAX_INVITES + " reached");
    return;
  }
  sheet.getRange(row, cols.invite).setValue(true);
  inviteRow_(sheet, row, cols);
}

/** Menu: invites every ticked row that hasn't been invited yet (e.g. after fixing a setup error). */
function inviteTicked() {
  var sheet = responseSheet_();
  var cols = columns_(sheet, false);
  if (!cols.invite) { setup(); cols = columns_(sheet, false); }
  var last = sheet.getLastRow();
  for (var r = 2; r <= last; r++) {
    if (sheet.getRange(r, cols.invite).getValue() === true) inviteRow_(sheet, r, cols);
  }
}

// ---------------------------------------------------------------- inviting

function inviteRow_(sheet, row, cols) {
  var lock = LockService.getDocumentLock();
  if (!lock.tryLock(30000)) return;
  try {
    var statusCell = sheet.getRange(row, cols.status);
    if (/^Invited/.test(String(statusCell.getValue()))) return; // never twice

    var email = String(sheet.getRange(row, cols.email).getValue() || "").trim().toLowerCase();
    if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email)) { statusCell.setValue("Not sent: no valid email in this row"); return; }
    if (CONFIG.SKIP_IPHONE && cols.phone) {
      var phone = String(sheet.getRange(row, cols.phone).getValue() || "");
      if (/iphone|\bios\b|ipad/i.test(phone)) { statusCell.setValue("Not sent: iPhone (the build is Android only)"); return; }
    }

    statusCell.setValue("Sending…");
    SpreadsheetApp.flush();
    try {
      var project = "projects/" + CONFIG.PROJECT_NUMBER;
      call_("post", project + "/testers:batchAdd", { emails: [email] });
      call_("post", project + "/groups/" + CONFIG.GROUP + ":batchJoin", { emails: [email] });
      var release = latestRelease_();
      if (!release) { statusCell.setValue("Added to " + CONFIG.GROUP + "; no build uploaded yet, so no email"); return; }
      // Distributing the newest build to them is what sends Firebase's invite email.
      call_("post", release.name + ":distribute", { testerEmails: [email] });
      statusCell.setValue("Invited " + Utilities.formatDate(new Date(), Session.getScriptTimeZone(), "MM-dd HH:mm") +
        " · build " + release.displayVersion);
    } catch (e) {
      statusCell.setValue("Error: " + e.message);
    }
  } finally {
    lock.releaseLock();
  }
}

function latestRelease_() {
  var r = call_("get", "projects/" + CONFIG.PROJECT_NUMBER + "/apps/" + CONFIG.APP_ID + "/releases?pageSize=1&orderBy=" +
    encodeURIComponent("createTime desc"));
  return r.releases && r.releases.length ? r.releases[0] : null;
}

/** One App Distribution API call as the Sheet's owner. x-goog-user-project bills it to the Firebase project. */
function call_(method, path, body) {
  var options = {
    method: method,
    headers: { Authorization: "Bearer " + ScriptApp.getOAuthToken(), "x-goog-user-project": CONFIG.PROJECT_ID },
    muteHttpExceptions: true
  };
  if (body) { options.contentType = "application/json"; options.payload = JSON.stringify(body); }
  var res = UrlFetchApp.fetch(API + path, options);
  var code = res.getResponseCode(), text = res.getContentText();
  var json = {};
  try { json = text ? JSON.parse(text) : {}; } catch (e) {}
  if (code >= 200 && code < 300) return json;
  var msg = (json.error && json.error.message) || text.substring(0, 200);
  if (code === 403 && /serviceusage/i.test(msg))
    msg = "this Google account needs the Service Usage Consumer role on the Firebase project (README step 3). " + msg;
  if (code === 403 && /has not been used|is disabled/i.test(msg))
    msg = "turn on the Firebase App Distribution API in the project (README step 3). " + msg;
  throw new Error(code + ": " + msg.substring(0, 300));
}

// ---------------------------------------------------------------- sheet helpers

/** The form's response sheet: the one linked to a form, else the first sheet. */
function responseSheet_() {
  var sheets = SpreadsheetApp.getActive().getSheets();
  for (var i = 0; i < sheets.length; i++) {
    try { if (sheets[i].getFormUrl()) return sheets[i]; } catch (e) {} // no form link, or not allowed to read it
  }
  return sheets[0];
}

/** Column numbers by header. With add=true, appends the Invite and status columns when they're missing. */
function columns_(sheet, add) {
  var lastCol = Math.max(sheet.getLastColumn(), 1);
  var headers = sheet.getRange(1, 1, 1, lastCol).getValues()[0].map(function (h) { return String(h).trim(); });
  var find = function (test) { for (var i = 0; i < headers.length; i++) if (test(headers[i])) return i + 1; return 0; };
  var cols = {
    email: find(function (h) { return /e-?mail/i.test(h); }),
    phone: find(function (h) { return /phone/i.test(h); }),
    invite: find(function (h) { return h === INVITE_HEADER; }),
    status: find(function (h) { return h === STATUS_HEADER; })
  };
  if (add) {
    if (!cols.email) throw new Error("No email column found: the header must contain \"email\".");
    if (!cols.invite) { cols.invite = sheet.getLastColumn() + 1; sheet.getRange(1, cols.invite).setValue(INVITE_HEADER); }
    if (!cols.status) { cols.status = sheet.getLastColumn() + 1; sheet.getRange(1, cols.status).setValue(STATUS_HEADER); }
  }
  return cols;
}

function invitedCount_(sheet, cols) {
  var last = sheet.getLastRow();
  if (last < 2) return 0;
  return sheet.getRange(2, cols.status, last - 1, 1).getValues()
    .filter(function (v) { return /^Invited/.test(String(v[0])); }).length;
}

function checkConfig_() {
  for (var k in CONFIG) {
    if (/^YOUR_/.test(String(CONFIG[k]))) throw new Error("Fill in CONFIG." + k + " at the top of Code.gs first.");
  }
}
