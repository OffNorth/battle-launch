// Site de téléchargement : liens vers la dernière version publiée sur GitHub, langue, bouton adapté à l'appareil. Aucun suivi, aucun cookie.
"use strict";
const repo = "OffNorth/battle-launch", files = [...document.querySelectorAll("[data-f]")], parts = [...document.querySelectorAll("[data-t]")];


const en = {
  h1: "A whole bay to drive, fly and live in.", lead: "A free open-world 3D game, with no account and no ads. Play alone, or with up to eight online: PC, Android and iPhone play together.", get: "Download", dl: "Choose your device", none: "No version has been published here yet. The buttons will work once it is online.",
  pc: "The launcher installs the game, keeps it up to date and starts it. Windows 10 or 11, 64-bit.", pcb: "Download the launcher", how: "How to install it", pc1: "Open the ZIP, extract it, then run <b>MarlowBay-Launcher.exe</b>.", pc2: "The program is not signed: if Windows says “Windows protected your PC”, choose <b>More info</b>, then <b>Run anyway</b>.", pc3: "Press <b>Install</b>, then <b>Play</b>.", zip: "Get the game alone, without the launcher (ZIP)",
  an: "Android 7 or later, 64-bit phone. The file installs directly, without the Play Store.", anb: "Download the APK", an1: "Download the file on your phone, then open it.", an2: "Android asks you to let your browser install apps: accept, then go back.", an3: "Press <b>Install</b>. To update, do it again: your saved games are kept.",
  io: "iOS 15 or later. Apple does not allow direct installation: you need a computer and your Apple ID.", iob: "Download the IPA", io1: "On a computer, install a signing tool such as <b>AltStore</b> or <b>Sideloadly</b>.", io2: "Plug in the iPhone, pick <b>MarlowBay.ipa</b> and sign it with your own Apple ID.", io3: "On the iPhone, turn on Developer Mode and trust your certificate in Settings. With a free Apple ID, you have to sign it again every 7 days.",
  sh: "In the bay", s1: "The drift circuit in the mountains", s2: "A garage of your own, with your cars inside", s3: "A helicopter waits on the rooftops", s4: "A downtown avenue", s5: "Taking off from the military base", s6: "Any car can change hands", real: "Pictures taken in the game, not retouched.",
  srv: "Host a game", srvp: "One Windows PC left on is enough to open a server for your friends.", srvb: "Download the server (ZIP)", foot: "Marlow Bay is an original game. Its places, brands and characters are fictional; illegal activities are only game rules.", src: "Source code on GitHub"
};
const fr = Object.fromEntries(parts.map(e => [e.dataset.t, e.innerHTML])), button = document.getElementById("lang"), ver = document.getElementById("ver"); let release = null;
let lang = "fr"; try { lang = localStorage.getItem("lang") || (navigator.language.startsWith("fr") ? "fr" : "en"); } catch { /* stockage refusé : français */ }

function show() {
  const t = lang === "fr" ? fr : en; document.documentElement.lang = lang; document.title = lang === "fr" ? "Marlow Bay – Télécharger le jeu" : "Marlow Bay – Download the game"; for (const e of parts) e.innerHTML = t[e.dataset.t]; button.textContent = lang === "fr" ? "English" : "Français";
  if (!release) return; const day = new Date(release.published_at); const num = /\d+\.\d+\.\d+/.exec(`${release.tag_name} ${release.name}`), date = day.toLocaleDateString(lang, { day: "numeric", month: "long", year: "numeric" }); ver.textContent = num ? `Version ${num[0]}, ${date}` : `${lang === "fr" ? "Publié le" : "Published on"} ${date}`;
  for (const a of files) { const f = release.assets.find(x => x.name === a.dataset.f) || release.assets.find(x => x.name.replace(/[ ._]\(?\d\)?(?=\.\w+$)/, "") === a.dataset.f), note = a.parentElement.querySelector("small"); if (f) a.href = f.browser_download_url; /* nom publié avec « _1 » ajouté par le navigateur : on suit le vrai fichier */ if (f && note) note.textContent = f.size < 1e6 ? `${Math.round(f.size / 1e3)} ${lang === "fr" ? "Ko" : "KB"}` : `${Math.round(f.size / 1e6)} ${lang === "fr" ? "Mo" : "MB"}`; }
}
button.addEventListener("click", () => { lang = lang === "fr" ? "en" : "fr"; try { localStorage.setItem("lang", lang); } catch { /* sans mémoire */ } show(); });
const ua = navigator.userAgent, device = /Android/.test(ua) ? "android" : /iPhone|iPad/.test(ua) || (/Macintosh/.test(ua) && navigator.maxTouchPoints > 1) ? "ios" : "pc"; document.getElementById("best").href = "#" + device; const own = document.getElementById(device); own.parentElement.insertBefore(own, document.querySelector("article"));
show();
fetch(`https://api.github.com/repos/${repo}/releases/latest`).then(r => { if (r.status === 404) document.getElementById("none").hidden = false; return r.ok ? r.json() : null; }).then(r => { if (r) { release = r; document.getElementById("none").hidden = r.assets.length > 0; show(); } }).catch(() => { /* sans réseau ou limite atteinte : les liens marchent quand même */ });
