// Fills the page from js/config.js and adds the small bits of play. No libraries.
(function () {
  var S = window.SITE || {};
  var name = S.name || "Thornvale";
  var studio = S.studio || "Tinderfox Games";

  // Name, pitch, contact, year.
  document.querySelectorAll("[data-game]").forEach(function (el) { el.textContent = name; });
  document.querySelectorAll("[data-studio]").forEach(function (el) { el.textContent = studio; });
  document.title = document.title.replace(/Thornvale/g, name);
  var h1 = document.querySelector("h1.logo"); if (h1) h1.setAttribute("aria-label", name);
  if (S.pitch) document.querySelectorAll("[data-pitch]").forEach(function (el) { el.textContent = S.pitch; });
  if (S.contactEmail) document.querySelectorAll("[data-contact]").forEach(function (a) {
    a.textContent = S.contactEmail; a.href = "mailto:" + S.contactEmail;
  });
  document.querySelectorAll("[data-year]").forEach(function (el) { el.textContent = new Date().getFullYear(); });

  // Joining the playtest: every "Join" button opens a two-step panel. Without JavaScript they lead to the same steps on the front page.
  var group = S.groupUrl, play = S.playUrl;
  document.querySelectorAll("[data-group]").forEach(function (a) { a.href = group; });
  document.querySelectorAll("[data-play]").forEach(function (a) { a.href = play; });
  var iPhone = !/Android/.test(navigator.userAgent) && (/iPhone|iPad|iPod/.test(navigator.userAgent) || (/Mac/.test(navigator.platform) && navigator.maxTouchPoints > 1));
  if (iPhone) document.querySelectorAll(".android-only").forEach(function (n) { n.hidden = false; });
  var panel;
  function openPanel() {
    if (!panel) {
      panel = document.createElement("dialog");
      panel.className = "join"; panel.setAttribute("aria-labelledby", "join-title");
      panel.innerHTML =
        '<button class="join-x" type="button" aria-label="Close">×</button>' +
        '<h2 id="join-title">Two steps and you’re in</h2>' +
        (iPhone ? '<p class="android-only">The playtest is Android only for now. You’ll need an Android phone to play.</p>' : '') +
        '<ol><li><div><b>Join the tester group</b><span>Tap “Join group”, with the Google account you use on your Android phone.</span></div>' +
        '<a class="btn btn-gold" target="_blank" rel="noopener" data-step>Join the group</a></li>' +
        '<li><div><b>Get the game</b><span>Tap “Become a tester”, then install it from Google Play.</span></div>' +
        '<a class="btn btn-gold" target="_blank" rel="noopener" data-step>Open Google Play</a></li></ol>' +
        '<p class="fine">Google Play says it isn’t available? Check it’s the same Google account, then try again in a few minutes.</p>' +
        '<p class="fine">Free. Ages 16 and up.</p>';
      var links = panel.querySelectorAll("[data-step]");
      links[0].href = group; links[1].href = play;
      links.forEach(function (a) { a.addEventListener("click", function () { a.closest("li").classList.add("done"); }); });
      panel.querySelector(".join-x").addEventListener("click", function () { panel.close(); });
      panel.addEventListener("click", function (e) { if (e.target === panel) panel.close(); });
      document.body.appendChild(panel);
    }
    panel.showModal();
  }
  document.querySelectorAll("[data-signup]").forEach(function (a) {
    a.addEventListener("click", function (e) {
      if (!window.HTMLDialogElement || e.metaKey || e.ctrlKey) return;
      e.preventDefault(); openPanel();
    });
  });

  // Silent gameplay loops: they load and play only while on screen. With reduced motion they wait for a tap instead.
  var quiet = window.matchMedia && matchMedia("(prefers-reduced-motion: reduce)").matches;
  var loops = document.querySelectorAll("video.loop");
  if (quiet || !window.IntersectionObserver) loops.forEach(function (v) { v.controls = true; });
  else {
    var watch = new IntersectionObserver(function (es) {
      es.forEach(function (e) {
        if (e.isIntersecting) { var p = e.target.play(); if (p) p.catch(function () { e.target.controls = true; }); }
        else e.target.pause();
      });
    }, { threshold: .25 });
    loops.forEach(function (v) { watch.observe(v); });
  }

  // Bestiary: tap a card, it boings and says something.
  document.querySelectorAll(".card").forEach(function (c) {
    c.addEventListener("click", function () {
      document.querySelectorAll(".card .say").forEach(function (s) { s.remove(); });
      c.classList.remove("boing"); void c.offsetWidth; c.classList.add("boing");
      var s = document.createElement("span");
      s.className = "say"; s.textContent = c.getAttribute("data-line");
      c.appendChild(s);
      clearTimeout(c._t); c._t = setTimeout(function () { s.remove(); }, 2600);
    });
  });

  // Press kit copy buttons.
  document.querySelectorAll("[data-copy]").forEach(function (b) {
    b.addEventListener("click", function () {
      var el = document.getElementById(b.getAttribute("data-copy"));
      var text = el.innerText.trim();
      (navigator.clipboard ? navigator.clipboard.writeText(text) : Promise.reject()).then(
        function () { toast("Copied!"); },
        function () { toast("Select the text and copy it by hand."); });
    });
  });

  var t = document.querySelector(".toast"), tt;
  function toast(msg) {
    if (!t) return;
    t.textContent = msg; t.classList.add("show");
    clearTimeout(tt); tt = setTimeout(function () { t.classList.remove("show"); }, 2600);
  }
})();

// The home page's small logo waits until the big one has scrolled under the top bar.
(function () {
  var small = document.querySelector(".brand.tucked"), big = document.querySelector(".hero .logo-art");
  if (!small) return;
  if (!big || !window.IntersectionObserver) { small.classList.remove("tucked"); return; }
  new IntersectionObserver(function (seen) {
    small.classList.toggle("tucked", seen[seen.length - 1].isIntersecting);
  }, { rootMargin: "-60px 0px 0px 0px" }).observe(big);
})();
