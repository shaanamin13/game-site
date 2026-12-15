/*
 * Everything that is likely to change lives here.
 *
 * The game's name is not final (#19). Change `name` below and every heading, the page
 * title, the logo and the press text pick it up. The HTML keeps "Thornvale" as plain text
 * so the page still reads with JavaScript off; README.md has a one-line rename for that too.
 */
window.SITE = {
  name: "Thornvale",

  // The studio: shown in the press fact sheet and the footer.
  studio: "Tinderfox Games",

  // One line, used in the hero and the press kit.
  pitch: "A pocket-sized MMO of wolves, loot and the restless dead, built for thumbs and short sessions.",

  // Playtest sign-up. Placeholder for now: put a form link here (Google Form, Tally, ...).
  // While it starts with "#", the button shows a "sign-ups open soon" note instead of leaving the page.
  signupUrl: "https://docs.google.com/forms/d/e/1FAIpQLScQdkDLO5Q0R_6rDHXST3a146wUxLbdEhGh5d-EDM2WDzhEzg/viewform",

  // Press and general contact: the studio address, never a personal one.
  contactEmail: "tinderfoxgames@gmail.com",

  // Gameplay videos. Leave src empty to show a "video coming" slot.
  // src can be an .mp4/.webm path (e.g. "media/video/trailer.mp4") or a YouTube embed URL
  // ("https://www.youtube-nocookie.com/embed/VIDEO_ID").
  videos: [
    { title: "Teaser", src: "media/video/teaser.mp4", poster: "media/video/teaser.jpg" },
    { title: "Combat: Strike, Grit and abilities", src: "", poster: "media/shots/wolfrun.jpg" },
    { title: "The Hollow Barrow: the Barrow King", src: "", poster: "media/shots/throne.jpg" }
  ]
};
