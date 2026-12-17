/**
 * Makes the end-of-playtest survey as a Google Form, with its own response Sheet. Questions from
 * mobile-mmo/docs/PLAYTEST_M7.md "Survey" (5 minutes, after day 3 and at the end). Run once:
 * script.google.com → New project → paste this → Run createSurvey → allow. The log prints the links.
 * Running it again makes a second form; edit the first one in Forms instead.
 */
function createSurvey() {
  var form = FormApp.create("Thornvale playtest survey");
  form.setDescription(
    "Thanks for playing! This takes about 5 minutes. Honest answers help the most: “I got bored” is more " +
    "useful than “it's cool”. Answers are only used to improve the game.");
  form.setCollectEmail(false);
  form.setProgressBar(true);

  form.addTextItem().setTitle("Your character name (or the nickname you signed up with)")
    .setHelpText("So I can match your answers to how your game went.").setRequired(true);

  form.addMultipleChoiceItem().setTitle("How would you feel if you could no longer play Thornvale?")
    .setChoiceValues(["Very disappointed", "Somewhat disappointed", "Not disappointed"]).setRequired(true);

  form.addParagraphTextItem().setTitle("What did you enjoy most?");
  form.addParagraphTextItem().setTitle("What was the most frustrating moment?");
  form.addParagraphTextItem().setTitle("When did you stop your longest session, and why?");
  form.addParagraphTextItem().setTitle("Did you group with anyone? Why or why not?");

  form.addScaleItem().setTitle("“I wanted the next piece of gear”")
    .setBounds(1, 5).setLabels("Not at all", "Very much").setRequired(true);
  form.addScaleItem().setTitle("“I wanted to see what's in the next zone or dungeon”")
    .setBounds(1, 5).setLabels("Not at all", "Very much").setRequired(true);

  form.addParagraphTextItem()
    .setTitle("Did you see anyone or anything you wanted to be like (gear, the champion statue)? What?");
  form.addTextItem().setTitle("What other mobile games do you play most?");
  form.addParagraphTextItem().setTitle("Would you tell a friend about it? Why or why not?");
  form.addParagraphTextItem().setTitle("Anything else?");

  form.setConfirmationMessage("Thank you! This really helps decide what Thornvale becomes.");

  var sheet = SpreadsheetApp.create("Thornvale playtest survey (Responses)");
  form.setDestination(FormApp.DestinationType.SPREADSHEET, sheet.getId());

  Logger.log("Share this link: " + form.getPublishedUrl());
  Logger.log("Edit the form:   " + form.getEditUrl());
  Logger.log("Responses sheet: " + sheet.getUrl());
}
