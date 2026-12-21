/**
 * Playtest invites: tick "Invite" on a sign-up row in the form's response Sheet, and the person gets an email with
 * the two links they need for the Google Play closed test: the tester Google Group, then the Play opt-in page.
 *
 * Google Play only lets in Google accounts that are members of the tester group, and a script can't add people to
 * a consumer Google Group, so the email asks them to join it themselves (one click, with their phone's account).
 *
 * Lives in the Sheet: Extensions → Apps Script. Setup steps: README.md next to this file.
 * The email is sent from the Google account that owns the Sheet, so keep the Sheet on the studio account.
 */
var CONFIG = {
  GAME: "Thornvale",
  STUDIO: "Tinderfox Games",
  GROUP_URL: "https://groups.google.com/g/thornvale-playtest",
  OPT_IN_URL: "https://play.google.com/apps/testing/com.tinderfoxgames.thornvale",
  REPLY_TO: "tinderfoxgames@gmail.com",
  AUTO_INVITE: false,  // true = email every new sign-up as it arrives, no ticking
  SKIP_IPHONE: true,   // never email someone whose phone answer mentions iPhone/iOS (the test is Android only)
  MAX_INVITES: 0       // AUTO_INVITE stops after this many invited rows; 0 = no cap
};

var INVITE_HEADER = "Invite";
var STATUS_HEADER = "Invite status";

// ---------------------------------------------------------------- menu and setup

function onOpen() {
  SpreadsheetApp.getUi().createMenu("Playtest")
    .addItem("Set up (run once)", "setup")
    .addItem("Send the invite to myself (test)", "testEmail")
    .addItem("Invite all ticked rows now", "inviteTicked")
    .addToUi();
}

/** Adds the Invite and status columns, checkboxes, and the edit + form triggers. Safe to run again. */
function setup() {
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
  SpreadsheetApp.getActive().toast("Ready. Tick Invite on a row to email that person the test links.", "Playtest", 8);
}

/** Sends the invite email to the account running the script, so you can read it before anyone else gets it. */
function testEmail() {
  var me = Session.getEffectiveUser().getEmail();
  sendInvite_(me, "");
  SpreadsheetApp.getUi().alert("Sent a test invite to " + me + ".\n\nEmails left today: " + MailApp.getRemainingDailyQuota());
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

/** Menu: invites every ticked row that hasn't been invited yet (e.g. after the daily email limit). */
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
      if (/iphone|\bios\b|ipad/i.test(phone)) { statusCell.setValue("Not sent: iPhone (the test is Android only)"); return; }
    }
    var nick = cols.nick ? String(sheet.getRange(row, cols.nick).getValue() || "").trim() : "";

    statusCell.setValue("Sending…");
    SpreadsheetApp.flush();
    try {
      sendInvite_(email, nick);
      statusCell.setValue("Invited " + Utilities.formatDate(new Date(), Session.getScriptTimeZone(), "MM-dd HH:mm"));
    } catch (e) {
      statusCell.setValue("Error: " + e.message);
    }
  } finally {
    lock.releaseLock();
  }
}

/** The invite email: join the group with the phone's Google account, then opt in and install from Play. */
function sendInvite_(email, nick) {
  if (MailApp.getRemainingDailyQuota() < 1) throw new Error("daily email limit reached; tick again tomorrow");
  var hi = nick ? "Hi " + nick + "," : "Hi,";
  var subject = "You're in: the " + CONFIG.GAME + " playtest on Google Play";
  var text = [
    hi, "",
    "Thanks for signing up to playtest " + CONFIG.GAME + ". Two steps to get it on your phone:", "",
    "1. Join the tester group with the Google account you use on your phone:",
    "   " + CONFIG.GROUP_URL,
    "   (Click \"Join group\". It's only a tester list: you won't get group emails.)", "",
    "2. On your phone, open this link, tap \"Become a tester\", then install from Google Play:",
    "   " + CONFIG.OPT_IN_URL, "",
    "If Play says the app isn't available, check that you're signed in to Play with the same Google account you used",
    "for the group, and give it a few minutes after joining.", "",
    "Updates arrive through the Play Store like any other app. Send feedback from the in-game Menu, or just reply",
    "to this email.", "",
    "Thanks for helping,",
    CONFIG.STUDIO
  ].join("\n");
  var html = [
    "<p>" + esc_(hi) + "</p>",
    "<p>Thanks for signing up to playtest " + esc_(CONFIG.GAME) + ". Two steps to get it on your phone:</p>",
    "<ol>",
    "<li><b>Join the tester group</b> with the Google account you use on your phone: ",
    "<a href=\"" + CONFIG.GROUP_URL + "\">" + CONFIG.GROUP_URL + "</a><br>",
    "Click <i>Join group</i>. It's only a tester list: you won't get group emails.</li>",
    "<li><b>On your phone</b>, open <a href=\"" + CONFIG.OPT_IN_URL + "\">" + CONFIG.OPT_IN_URL + "</a>, ",
    "tap <i>Become a tester</i>, then install from Google Play.</li>",
    "</ol>",
    "<p>If Play says the app isn't available, check that you're signed in to Play with the same Google account you used ",
    "for the group, and give it a few minutes after joining.</p>",
    "<p>Updates arrive through the Play Store like any other app. Send feedback from the in-game Menu, or just reply to ",
    "this email.</p>",
    "<p>Thanks for helping,<br>" + esc_(CONFIG.STUDIO) + "</p>"
  ].join("");
  MailApp.sendEmail({ to: email, subject: subject, body: text, htmlBody: html, name: CONFIG.STUDIO, replyTo: CONFIG.REPLY_TO });
}

function esc_(s) {
  return String(s).replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;").replace(/"/g, "&quot;");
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
    nick: find(function (h) { return /nick ?name|what should we call you/i.test(h); }),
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
