/*
 * Everything that is likely to change lives here.
 *
 * The game's name is not final (#19). Change `name` below and every heading, the page
 * title and the press text pick it up (the logo is a picture, media/logo.svg). The HTML keeps "Thornvale" as plain text
 * so the page still reads with JavaScript off; README.md has a one-line rename for that too.
 */
window.SITE = {
  name: "Thornvale",

  // The studio: shown in the press fact sheet and the footer.
  studio: "Tinderfox Games",

  // One line, used in the hero and the press kit.
  pitch: "A cozy, funny pocket MMO where the lights are going out, and you carry the fire back.",

  // Joining the playtest takes two links, no form: the tester group (its settings must say "Anyone on the web can join"),
  // then the Google Play test page. The group link signs people in first and opens the group's About page: its main page
  // says "You don't have permission", because only managers can see conversations. The same two links are plain HTML in index.html, for visitors without JavaScript.
  groupUrl: "https://accounts.google.com/ServiceLogin?passive=true&continue=https%3A%2F%2Fgroups.google.com%2Fg%2Fthornvale-playtest%2Fabout",
  playUrl: "https://play.google.com/apps/testing/com.tinderfoxgames.thornvale",

  // Press and general contact: the studio address, never a personal one.
  contactEmail: "tinderfoxgames@gmail.com"
};
