# Playtest invites from the sign-up form

The playtest runs as a Google Play **closed test**. Play only lets in Google accounts that are members of the tester
group `thornvale-playtest@googlegroups.com`, and a script can't add people to a consumer Google Group. So the invite
is an email with two links: join the group, then opt in on Play and install.

The sign-up form's responses land in a Google Sheet. This Apps Script adds an **Invite** checkbox to each row. Tick
it, and the person is emailed those two links from the Sheet owner's Gmail. The **Invite status** column says what
happened.

Choosing who gets in stays manual on purpose: the playtest plan (`mobile-mmo/docs/PLAYTEST_M7.md`) wants a mix of
phones and some non-MMO players, not the first 15 people. Set `AUTO_INVITE: true` to email everyone as they sign up
(with `MAX_INVITES` as a cap). The form's own confirmation message (below) also shows the links, so anyone can join
straight away; the email is the reminder that it's their turn.

Rows already marked "Invited" are never sent twice. Rows without a valid email, or whose phone answer mentions
iPhone/iOS (`SKIP_IPHONE`), are skipped with a reason. A column whose header mentions "nickname" is used for the
greeting.

## Setup (once, about 5 minutes)

Do this signed in as the studio account (tinderfoxgames@gmail.com): the email goes out from whoever owns the Sheet.

1. **Form → Sheet.** In the form: **Responses → Link to Sheets → Create a new spreadsheet** (or keep the existing one).
   The form needs an email (Settings → Responses → Collect email addresses, or a question with "email" in it) and,
   for the iPhone filter, a question with "phone" in it.
2. **Paste the script.** In the Sheet: **Extensions → Apps Script.** Replace `Code.gs` with this folder's `Code.gs`.
   Then **Project Settings (gear) → Show "appsscript.json" manifest file**, open it in the editor and replace it with
   this folder's `appsscript.json`. Save. `CONFIG` at the top already has the group and Play links.
3. **Run Set up.** Reload the Sheet. A **Playtest** menu appears: **Set up (run once)**. Google asks you to approve
   the script (send email as you, edit this Sheet). It shows "Google hasn't verified this app" because it's your own
   unpublished script: **Advanced → Go to … (unsafe) → Allow.** Set up adds the two columns, the checkboxes and the
   triggers. Running it again is safe.
4. **Test.** **Playtest → Send the invite to myself (test)** emails the invite to the studio account, so you can read
   it first.

Then tick **Invite** on a row.

The group must let people join themselves: groups.google.com → thornvale-playtest → Group settings → **Who can join
the group: Anyone on the web can ask** or **can join**. "Ask" means you approve each request in the group, which is a
second gate on who gets in. Keep **Who can see members** on group managers only.

## Form confirmation message

Form → Settings → Presentation → **Confirmation message**:

```
Thanks for signing up! Two steps to get Thornvale on your phone:

1. Join the tester group with the Google account you use on your phone:
https://groups.google.com/g/thornvale-playtest

2. Open this link on your phone and tap "Become a tester", then install from Google Play:
https://play.google.com/apps/testing/com.tinderfoxgames.thornvale

Updates arrive through the Play Store like any other app.
```

The Play link only works once Google has approved the closed test.

## When something goes wrong

The status cell shows the error. **Playtest → Invite all ticked rows now** retries every ticked row that isn't
"Invited" yet.

| Status / report | Fix |
|---|---|
| `Error: daily email limit reached` | A free Gmail account sends about 100 script emails a day. Tick again tomorrow, or use the menu retry |
| `Error: … permission …` | Run **Set up** again and approve the script |
| A tester says Play shows "not available" | They joined the group with a different Google account than their phone's Play account, or the review isn't approved yet |

To remove someone: groups.google.com → thornvale-playtest → People → Members → remove. They stop getting updates.
