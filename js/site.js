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

  // Sign-up buttons: a real link once config has one, a friendly note until then.
  var url = S.signupUrl || "#signup-soon";
  document.querySelectorAll("[data-signup]").forEach(function (a) {
    a.href = url;
    if (url.charAt(0) === "#") {
      a.addEventListener("click", function (e) {
        e.preventDefault();
        burst(a);
        toast("Sign-ups open soon. Check back in a few days!");
        document.querySelectorAll(".signup-note").forEach(function (n) { n.hidden = false; });
      });
    } else { a.target = "_blank"; a.rel = "noopener"; }
  });

  // Videos: a player when there's a source, a marked slot when there isn't.
  var box = document.querySelector("[data-videos]");
  (S.videos || []).forEach(function (v) {
    var d = document.createElement("div");
    d.className = "video";
    if (v.src && /youtube|vimeo/.test(v.src)) {
      d.innerHTML = '<iframe loading="lazy" allowfullscreen allow="encrypted-media; picture-in-picture"></iframe>';
      d.firstChild.src = v.src; d.firstChild.title = v.title;
    } else if (v.src) {
      var vid = document.createElement("video");
      vid.controls = true; vid.preload = "none"; vid.playsInline = true;
      if (v.poster) vid.poster = v.poster;
      vid.src = v.src; d.appendChild(vid);
    } else {
      d.className += " video-slot";
      if (v.poster) d.style.backgroundImage = "url(" + v.poster + ")";
      d.innerHTML = '<div class="vs"><div class="play"></div><b></b><span class="soon">Video coming soon</span></div>';
      d.querySelector("b").textContent = v.title;
    }
    box && box.appendChild(d);
  });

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

  // A little shower of the game's coins from whatever was clicked.
  var still = window.matchMedia && matchMedia("(prefers-reduced-motion: reduce)").matches;
  function burst(el) {
    if (still || !el.animate) return;
    var r = el.getBoundingClientRect(), x = r.left + r.width / 2, y = r.top + r.height / 2;
    for (var i = 0; i < 14; i++) {
      var c = document.createElement("img");
      c.src = i % 5 === 4 ? "media/icons/embercap.png" : "media/icons/gold.png";
      c.className = "coin"; c.alt = "";
      c.style.left = (x - 17) + "px"; c.style.top = (y - 17) + "px";
      document.body.appendChild(c);
      var dx = (Math.random() - .5) * 360, up = 120 + Math.random() * 160, spin = (Math.random() - .5) * 720;
      c.animate([
        { transform: "translate(0,0) rotate(0) scale(.6)", opacity: 1 },
        { transform: "translate(" + dx * .6 + "px," + -up + "px) rotate(" + spin / 2 + "deg) scale(1.1)", opacity: 1, offset: .45 },
        { transform: "translate(" + dx + "px," + (220 - up / 3) + "px) rotate(" + spin + "deg) scale(.9)", opacity: 0 }
      ], { duration: 1100 + Math.random() * 400, easing: "cubic-bezier(.2,.7,.4,1)" }).onfinish = (function (n) { return function () { n.remove(); }; })(c);
    }
  }
  document.querySelectorAll(".loot").forEach(function (l) { l.addEventListener("click", function () { burst(l); }); });

  var t = document.querySelector(".toast"), tt;
  function toast(msg) {
    if (!t) return;
    t.textContent = msg; t.classList.add("show");
    clearTimeout(tt); tt = setTimeout(function () { t.classList.remove("show"); }, 2600);
  }
})();
