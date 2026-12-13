#!/usr/bin/env python3
"""Writes index.html and compositions/*.html for the Wake the Temple timelapse.
Times are on the 124 BPM beat grid (b = 60/124 s). Re-run after changing a number here."""
import os

B = 60 / 124
def t(beats): return round(beats * B, 3)

ROOT = os.path.dirname(os.path.abspath(__file__))
os.makedirs(os.path.join(ROOT, "compositions"), exist_ok=True)

CSS = """
#root{position:absolute;inset:0;overflow:hidden;background:#22190F}
.shot{position:absolute;inset:0;overflow:hidden}
.cam{position:absolute;inset:0;transform-origin:50% 50%}
.cam img,.cam video,img.full{position:absolute;left:0;top:0;width:1920px;height:1080px;object-fit:cover}
.plate{position:absolute;left:96px;bottom:96px}
.pin{background:#E8D5B0;padding:24px 40px 30px;color:#22190F;display:inline-block}
.date{font-family:'Oswald';font-weight:600;font-size:40px;letter-spacing:.06em;color:#A4471B;text-transform:uppercase;line-height:1;margin-bottom:12px}
.line{font-family:'Archivo Black';font-size:64px;line-height:1.05;letter-spacing:-0.01em;white-space:nowrap}
.w{display:inline-block}
.num{color:#A4471B;display:inline-block;text-align:right;font-variant-numeric:tabular-nums}
"""

JS_HELPERS = """
const tl = gsap.timeline({ paused: true });
function plateIn(id, at){
  tl.fromTo(id+' .pin',{clipPath:'inset(0% 100% 0% 0%)'},{clipPath:'inset(0% 0% 0% 0%)',duration:.45,ease:'expo.out'},at);
  tl.fromTo(id+' .w',{opacity:0,filter:'blur(6px)'},{opacity:1,filter:'blur(0px)',duration:.13,stagger:.067,ease:'power2.out'},at+.12);
}
function plateOut(id, at){
  tl.to(id+' .pin',{opacity:0,filter:'blur(8px)',duration:.18,ease:'power2.in'},at);
}
function push(id, at, dur, to){ tl.fromTo(id+' .cam',{scale:1},{scale:to||1.06,duration:dur,ease:'power1.inOut'},at); }
function pan(id, at, dur){ tl.fromTo(id+' .cam',{x:0},{x:-48,duration:dur,ease:'power1.inOut'},at); }
function blurIn(id, at){ tl.fromTo(id+' .cam',{filter:'blur(14px)'},{filter:'blur(0px)',duration:.16,ease:'power2.out'},at); }
function blurOut(id, at){ tl.fromTo(id+' .cam',{filter:'blur(0px)'},{filter:'blur(14px)',duration:.13,ease:'power2.in',immediateRender:false},at-.13); }
function whipIn(id, at){ tl.fromTo(id+' .cam',{x:120,scale:1.14,filter:'blur(18px)'},{x:0,scale:1,filter:'blur(0px)',duration:.22,ease:'power3.out'},at); }
function whipOut(sel, at){ tl.to(sel,{x:-120,scale:1.14,filter:'blur(18px)',duration:.22,ease:'power3.in'},at-.22); }
function count(id, at, to, dur){
  const o={v:0}; const el=document.querySelector(id);
  tl.fromTo(o,{v:0},{v:to,duration:dur,ease:'expo.out',onUpdate:()=>{el.textContent=Math.round(o.v).toLocaleString('en-US');}},at);
}
"""

def words(text):
    return " ".join(f'<span class="w">{w}</span>' for w in text.split())

def plate(pid, start, dur, line, date=None, extra=""):
    d = f'<div class="date w">{date}</div>' if date else ""
    return (f'<div id="{pid}" class="plate clip" data-start="{start}" data-duration="{dur}" data-track-index="5" style="z-index:20">'
            f'<div class="pin">{d}<div class="line">{extra}{words(line)}</div></div></div>')

def shot(sid, start, dur, src, z=1):
    return (f'<div id="{sid}" class="shot clip" data-layout-allow-overflow data-start="{start}" data-duration="{dur}" data-track-index="1" style="z-index:{z}">'
            f'<div class="cam"><img src="{src}" alt=""></div></div>')

def scene(cid, beats, body, script):
    dur = t(beats)
    html = f"""<template>
  <style>{CSS}</style>
  <div id="root" data-composition-id="{cid}" data-width="1920" data-height="1080">
    {body}
  </div>
  <script>{JS_HELPERS}
{script}
    window.__timelines["{cid}"] = tl;
  </script>
</template>
"""
    open(os.path.join(ROOT, "compositions", f"{cid}.html"), "w").write(html)
    return dur

scenes = []  # (id, start_beats, beats)

# 1. hook: phone photo (text on at frame 0), then the flipbook + counter
b6 = t(6); flip_step = t(0.5)
flips = "".join(
    f'<img id="hook-f{i+1:02d}" class="clip full" src="assets/flip/f{i+1:02d}.jpg" data-start="{round(b6 + i*flip_step,3)}" data-duration="{flip_step}" data-track-index="2" style="z-index:{3+i}" alt="">'
    for i in range(12))
body = (shot("hook-phone", 0, b6, "assets/img/phone.jpg")
        + plate("hook-p1", 0, b6, "This was a phone video", "November")
        + flips
        + plate("hook-p2", b6, t(6), "frames, every camera solved",
                extra='<span id="hook-n" class="num" style="width:3.2ch">0</span> '))
script = f"""push('#hook-phone',0,{b6},1.05);
plateIn('#hook-p2',{b6});
count('#hook-n',{b6+0.05},583,1.1);"""
scenes.append(("hook", 0, 12)); scene("hook", 12, body, script)

# 2. scan: masks, then the raw splat + counter
b4 = t(4)
body = (shot("scan-masks", 0, b4, "assets/img/masks.jpg")
        + plate("scan-p1", 0, b4, "Masking what to keep")
        + shot("scan-splat", b4, t(6), "assets/img/splat_raw.jpg", 2)
        + plate("scan-p2", b4, t(6), "splats: the temple in 3D",
                extra='<span id="scan-n" class="num" style="width:7.9ch">0</span> '))
script = f"""pan('#scan-masks',0,{b4});
plateIn('#scan-p1',0.04);
blurOut('#scan-masks',{b4});
blurIn('#scan-splat',{b4});
push('#scan-splat',{b4},{t(6)},1.06);
plateIn('#scan-p2',{b4+0.05});
count('#scan-n',{b4+0.1},2140000,1.3);"""
scenes.append(("scan", 12, 10)); scene("scan", 10, body, script)

# 3. solid: collider debug views
body = (shot("solid-a", 0, b4, "assets/img/colliders.jpg")
        + plate("solid-p1", 0, b4, "Splats aren't solid", "25 Nov")
        + shot("solid-b", b4, b4, "assets/img/colliders2.jpg", 2)
        + plate("solid-p2", b4, b4, "76 shapes made it walkable"))
script = f"""push('#solid-a',0,{b4},1.05);
plateIn('#solid-p1',0.04);
pan('#solid-b',{b4},{b4});
plateIn('#solid-p2',{b4+0.04});
whipOut('#solid-b .cam',{t(8)});
whipOut('#solid-p2 .pin',{t(8)});"""
scenes.append(("solid", 22, 8)); scene("solid", 8, body, script)

# 4. world: empty hill, then the temple on the hill, zoom through into the footage
b3 = t(3)
body = (shot("world-a", 0, b3, "assets/img/hill_aerial.jpg")
        + shot("world-b", b3, b3, "assets/img/hill_view.jpg", 2)
        + plate("world-p", 0, t(6), "Then it needed a world", "3 Dec"))
script = f"""whipIn('#world-a',0);
push('#world-a',0.22,{b3-0.22},1.05);
plateIn('#world-p',0.12);
blurOut('#world-a',{b3});
blurIn('#world-b',{b3});
plateOut('#world-p',{t(6)-0.42});
tl.fromTo('#world-b .cam',{{scale:1}},{{scale:1.7,filter:'blur(10px)',duration:.4,ease:'power3.in',immediateRender:false}},{t(6)-0.4});"""
scenes.append(("world", 30, 6)); scene("world", 6, body, script)

# 5. firstrun: headset footage (hill walk at 3.9x, then dancers + DJ at real speed)
b16 = t(16); b8 = t(8)
body = (f'<div id="run-w1" class="shot" data-layout-allow-overflow><div class="cam"><video id="run-hill" class="clip" src="assets/video/hill_walk.mp4" muted playsinline data-start="0" data-duration="{b16}" data-track-index="1"></video></div></div>'
        + plate("run-p1", 0, b16, "First run on a Quest 2", "7 Dec")
        + f'<div id="run-w2" class="shot" data-layout-allow-overflow style="z-index:2"><div class="cam"><video id="run-dance" class="clip" src="assets/video/dancers.mp4" muted playsinline data-start="{b16}" data-duration="{b8}" data-track-index="2"></video></div></div>'
        + plate("run-p2", b16, b8, "A DJ and dancers on the beat"))
script = f"""tl.fromTo('#run-w1 .cam',{{scale:1.15}},{{scale:1,duration:.45,ease:'expo.out'}},0);
plateIn('#run-p1',0.5);
plateIn('#run-p2',{b16+0.06});
whipOut('#run-w2 .cam',{b16+b8});
whipOut('#run-p2 .pin',{b16+b8});"""
scenes.append(("firstrun", 36, 24)); scene("firstrun", 24, body, script)

# 6. town from map data
body = (shot("town-a", 0, b4, "assets/img/town_plan.jpg")
        + shot("town-b", b4, b4, "assets/img/town.jpg", 2)
        + plate("town-p", 0, b8, "A town from real map data", "9 Dec"))
script = f"""whipIn('#town-a',0);
push('#town-a',0.22,{b4-0.22},1.05);
plateIn('#town-p',0.12);
blurOut('#town-a',{b4});
blurIn('#town-b',{b4});
pan('#town-b',{b4},{b4});"""
scenes.append(("town", 60, 8)); scene("town", 8, body, script)

# 7. flight + the DJ's countdown (words at 0.10 / 0.80 / 1.40 s of dj_drop, placed at 34.774 s)
dj_at = t(76) - 2.00            # "Make some noise" (2.00 s into the clip) lands on the finale cut
scene_start = t(68)
n3 = round(dj_at + 0.10 - scene_start - 0.033, 3)
n2 = round(dj_at + 0.80 - scene_start - 0.033, 3)
n1 = round(dj_at + 1.40 - scene_start - 0.033, 3)
end = t(8)
NUMCSS = 'position:absolute;left:1340px;top:250px;width:340px;height:340px;background:#E8D5B0;color:#22190F;font-family:\'Archivo Black\';font-size:250px;line-height:340px;text-align:center'
def num(nid, s, e, ch):
    return f'<div id="{nid}" class="clip" data-start="{s}" data-duration="{round(e-s,3)}" data-track-index="6" style="z-index:30;position:absolute;inset:0"><div class="nb" style="{NUMCSS}">{ch}</div></div>'
body = (shot("flight-a", 0, b4, "assets/img/flight.jpg")
        + plate("flight-p", 0, b4, "Flown with a magic wand")
        + shot("flight-b", b4, b4, "assets/img/flight_lights.jpg", 2)
        + num("flight-n3", max(n3, b4), n2, "3") + num("flight-n2", n2, n1, "2") + num("flight-n1", n1, end, "1"))
script = f"""push('#flight-a',0,{b4},1.05);
plateIn('#flight-p',0.04);
push('#flight-b',{b4},{b4},1.07);
tl.fromTo('#flight-n3 .nb',{{scale:1.3}},{{scale:1,duration:.28,ease:'back.out(1.6)'}},{max(n3, b4)});
tl.fromTo('#flight-n2 .nb',{{scale:1.3}},{{scale:1,duration:.28,ease:'back.out(1.6)'}},{n2});
tl.fromTo('#flight-n1 .nb',{{scale:1.3}},{{scale:1,duration:.28,ease:'back.out(1.6)'}},{n1});"""
scenes.append(("flight", 68, 8)); scene("flight", 8, body, script)

# 8. finale on "Make some noise!"
body = shot("finale-a", 0, t(6), "assets/img/finale.jpg") + plate("finale-p", 0, t(6), "“Make some noise!”", "The DJ")
script = f"""tl.fromTo('#finale-a .cam',{{scale:1.12}},{{scale:1,duration:.5,ease:'expo.out'}},0);
plateIn('#finale-p',0.02);"""
scenes.append(("finale", 76, 6)); scene("finale", 6, body, script)

# 9. end card: sandstone floods in over the finale
title = "".join(f'<span class="l">{c if c != " " else "&nbsp;"}</span>' for c in "Wake the Temple")
body = (shot("end-bg", 0, b8, "assets/img/finale.jpg")
        + f'<div id="end-panel" class="clip" data-start="0" data-duration="{b8}" data-track-index="3" style="z-index:5;position:absolute;inset:0">'
          f'<div class="fill" style="position:absolute;inset:0;background:#E8D5B0"></div>'
          f'<div style="position:absolute;left:160px;top:330px;color:#22190F">'
          f'<div id="end-title" style="font-family:\'Archivo Black\';font-size:140px;line-height:1;letter-spacing:-0.015em">{title}</div>'
          f'<div id="end-l2" style="font-family:\'Inter\';font-weight:600;font-size:52px;margin-top:34px">{words("From a phone video to a Quest 2 game")}</div>'
          f'<div id="end-l3" style="font-family:\'Oswald\';font-weight:500;font-size:36px;letter-spacing:.05em;margin-top:30px;text-transform:uppercase">'
          f'<span class="w" style="color:#A4471B">12 Nov – 11 Dec</span> <span class="w">&nbsp;·&nbsp; Unity</span> <span class="w">&nbsp;·&nbsp; Gaussian splatting</span> <span class="w">&nbsp;·&nbsp; Blender</span></div>'
          f'</div></div>')
script = f"""tl.fromTo('#end-bg .cam',{{scale:1}},{{scale:1.04,duration:.5,ease:'power2.inOut'}},0);
tl.fromTo('#end-panel .fill',{{clipPath:'inset(0% 100% 0% 0%)'}},{{clipPath:'inset(0% 0% 0% 0%)',duration:.42,ease:'power2.inOut'}},0);
tl.fromTo('#end-title .l',{{opacity:0,filter:'blur(6px)'}},{{opacity:1,filter:'blur(0px)',duration:.16,stagger:.045,ease:'power2.out'}},0.36);
tl.fromTo('#end-l2 .w',{{opacity:0,filter:'blur(6px)'}},{{opacity:1,filter:'blur(0px)',duration:.13,stagger:.067,ease:'power2.out'}},1.05);
tl.fromTo('#end-l3 .w',{{opacity:0,filter:'blur(6px)'}},{{opacity:1,filter:'blur(0px)',duration:.13,stagger:.08,ease:'power2.out'}},1.6);"""
scenes.append(("endcard", 82, 8)); scene("endcard", 8, body, script)

TOTAL = t(90)
hosts = "\n".join(
    f'      <div id="{cid}" data-composition-id="{cid}" data-composition-src="compositions/{cid}.html" data-start="{t(sb)}" data-duration="{t(nb)}" data-track-index="1" data-track-kind="graphics" data-width="1920" data-height="1080"></div>'
    for cid, sb, nb in scenes)
index = f"""<!doctype html>
<html lang="en" data-resolution="landscape">
  <head>
    <meta charset="UTF-8" />
    <meta name="viewport" content="width=1920, height=1080" />
    <script src="https://cdn.jsdelivr.net/npm/gsap@3.15.0/dist/gsap.min.js"></script>
    <style>
      * {{ margin: 0; padding: 0; box-sizing: border-box; }}
      html, body {{ margin: 0; width: 1920px; height: 1080px; overflow: hidden; background: #22190F; }}
      #root {{ position: relative; width: 100%; height: 100%; }}
    </style>
  </head>
  <body>
    <div id="root" data-composition-id="main" data-start="0" data-duration="{TOTAL}" data-width="1920" data-height="1080">
{hosts}
      <audio id="music" class="clip" src="assets/audio/music.wav" data-start="0" data-duration="{TOTAL}" data-media-start="0.255" data-volume="0.85" data-track-index="10"></audio>
      <audio id="dj" class="clip" src="assets/audio/dj_drop.wav" data-start="{round(dj_at,3)}" data-duration="3.835" data-volume="1.5" data-track-index="11"></audio>
    </div>
    <script>
      const tl = gsap.timeline({{ paused: true }});
      window.__timelines["main"] = tl;
    </script>
  </body>
</html>
"""
open(os.path.join(ROOT, "index.html"), "w").write(index)
print("total", TOTAL, "dj at", round(dj_at, 3), "numbers", n3, n2, n1)
