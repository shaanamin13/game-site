# Playtest invites from the sign-up form

The playtest sign-up form's responses land in a Google Sheet. This Apps Script adds an **Invite** checkbox to each
row. Tick it, and the person is added to the Firebase App Distribution group `playtest` and sent the newest build.
Firebase emails them the invite. The **Invite status** column says what happened.

Choosing who gets in stays manual on purpose: the playtest plan (`mobile-mmo/docs/PLAYTEST_M7.md`) wants a mix of
phones and some non-MMO players, not the first 15 people. Set `AUTO_INVITE: true` to invite everyone as they sign up
(with `MAX_INVITES` as a cap).

What it does on a tick: `testers:batchAdd` → `groups/playtest:batchJoin` → the newest release `:distribute` to that
email. Rows already marked "Invited" are never sent twice. Rows without a valid email, or whose phone answer mentions
iPhone/iOS (`SKIP_IPHONE`), are skipped with a reason.

## Setup (once, about 10 minutes)

The account that does steps 2–5 must have access to the Firebase project (Firebase console → Users and permissions).
The script runs as that account.

1. **Form → Sheet.** In the form: **Responses → Link to Sheets → Create a new spreadsheet.** The form needs an email
   (Settings → Responses → Collect email addresses, or a question with "email" in it) and, for the iPhone filter, a
   question with "phone" in it.
2. **Paste the script.** In the Sheet: **Extensions → Apps Script.** Replace `Code.gs` with this folder's `Code.gs`
   and fill in `CONFIG` at the top (Firebase console → Project settings → General: Project ID, Project number, and
   the Android app's App ID). Then **Project Settings (gear) → Show "appsscript.json" manifest file**, open it in the
   editor and replace it with this folder's `appsscript.json`. Save.
3. **Let it use the Firebase project.** The script names the Firebase project on each call (`x-goog-user-project`),
   which needs one permission. As the project's **owner**, open
   [Google Cloud console → IAM](https://console.cloud.google.com/iam-admin/iam) for the project → **Grant access** →
   the account from step 2 → role **Service Usage Consumer**. If a later error says the API is disabled:
   APIs & Services → Library → **Firebase App Distribution API** → Enable.
4. **Run Set up.** Reload the Sheet. A **Playtest** menu appears: **Set up (run once)**. Google asks you to approve
   the script. It shows "Google hasn't verified this app" because it's your own unpublished script:
   **Advanced → Go to … (unsafe) → Allow.** Set up adds the two columns, the checkboxes and the triggers.
5. **Test.** **Playtest → Test the Firebase connection** shows the newest build and the group. Nothing is sent.

Then tick **Invite** on a row (try it on your own sign-up first).

## When something goes wrong

The status cell shows the error. **Playtest → Invite all ticked rows now** retries every ticked row that isn't
"Invited" yet. Common ones:

| Status | Fix |
|---|---|
| `403: … Service Usage Consumer …` | Step 3 |
| `403: … API … disabled / has not been used` | Step 3, enable the API |
| `403: The caller does not have permission` | The Sheet's script account isn't a member of the Firebase project |
| `404: … group …` | `CONFIG.GROUP` must be the group's alias (App Distribution → Testers & Groups) |
| `Added to playtest; no build uploaded yet` | Upload a build (`mobile-mmo/tools/distribute-apk.sh`), then retry |

To remove someone: Firebase console → App Distribution → Testers & Groups.
