#!/usr/bin/env python3
"""Writes index.html and compositions/*.html for "Wake the Temple: the build, re-run".
Every time is on the 124 BPM grid of the music (b = 60/124 s). Every number on screen comes
from the pipeline's own files (see PIPELINE_LOG.md). Re-run after changing anything here."""
import json, os

B = 60 / 124
def t(beats): return round(beats * B, 3)
ROOT = os.path.dirname(os.path.abspath(__file__))
os.makedirs(os.path.join(ROOT, "compositions"), exist_ok=True)

SAND, INK, HOT, DIM = "#E8D5B0", "#100D0A", "#D9662B", "#8C7D60"

CSS = f"""
#root{{position:absolute;inset:0;overflow:hidden;background:{INK}}}
.full{{position:absolute;left:0;top:0;width:1920px;height:1080px;object-fit:cover}}
.layer{{position:absolute;inset:0}}
canvas.gl{{position:absolute;left:0;top:0;width:1920px;height:1080px}}
.tag{{position:absolute;left:192px;top:120px;display:flex;align-items:center;gap:18px;font-family:'JetBrains Mono';font-weight:700;font-size:28px;letter-spacing:.12em;color:{SAND};text-transform:uppercase;white-space:nowrap}}
.tag b{{background:{HOT};color:{INK};padding:4px 12px;font-weight:800}}
.h{{font-family:'Archivo Black';font-size:72px;line-height:1.04;color:#F4E8CF;letter-spacing:-.01em;white-space:nowrap}}
.h em{{font-style:normal;color:{HOT}}}
.w{{display:inline-block}}
.term{{position:absolute;left:192px;bottom:120px;background:rgba(16,13,10,.88);border:1px solid #4a3d2c;padding:18px 26px;font-family:'JetBrains Mono';font-size:28px;line-height:1.6;color:{SAND};white-space:pre}}
.term .ln{{display:block}}
.term .p{{color:{HOT}}}
.term .c{{color:{DIM}}}
.stats{{position:absolute;right:192px;top:120px;text-align:right}}
.stat{{font-family:'Archivo Black';font-size:80px;color:#F4E8CF;line-height:1;font-variant-numeric:tabular-nums;white-space:nowrap}}
.stat.s{{font-size:56px}}
.lab{{font-family:'JetBrains Mono';font-size:28px;letter-spacing:.12em;color:#B8A67F;text-transform:uppercase;margin:8px 0 30px}}
.note{{position:absolute;font-family:'JetBrains Mono';font-size:22px;color:#A8987A;white-space:nowrap}}
.shade{{position:absolute;inset:0;background:linear-gradient(90deg,rgba(16,13,10,.82) 0%,rgba(16,13,10,.25) 45%,rgba(16,13,10,0) 70%)}}
.shadeB{{position:absolute;inset:0;background:linear-gradient(0deg,rgba(16,13,10,.94) 0%,rgba(16,13,10,.7) 28%,rgba(16,13,10,0) 55%),linear-gradient(180deg,rgba(16,13,10,.88) 0%,rgba(16,13,10,.5) 18%,rgba(16,13,10,0) 32%)}}
"""

JS = """
const tl = gsap.timeline({ paused: true });
function wordsIn(sel, at){ tl.fromTo(sel+' .w',{opacity:0,y:26},{opacity:1,y:0,duration:.32,stagger:.06,ease:'power3.out'},at); }
function fadeIn(sel, at, d){ tl.fromTo(sel,{opacity:0},{opacity:1,duration:d||.25,ease:'power2.out'},at); }
function fadeOut(sel, at, d){ tl.to(sel,{opacity:0,duration:d||.2,ease:'power2.in'},at); }
function tagIn(sel, at){ tl.fromTo(sel,{clipPath:'inset(0% 100% 0% 0%)'},{clipPath:'inset(0% 0% 0% 0%)',duration:.4,ease:'expo.out'},at); }
function typeLine(sel, at, d){ const n=(document.querySelector(sel).textContent||'').length;
  tl.fromTo(sel,{clipPath:'inset(0% 100% 0% 0%)'},{clipPath:'inset(0% 0% 0% 0%)',duration:d||Math.min(.9,n*.018),ease:'steps('+Math.max(1,n)+')'},at); }
function count(sel, at, from, to, d, dec){ const o={v:from}; const el=document.querySelector(sel);
  const f=v=>dec? v.toFixed(dec) : Math.round(v).toLocaleString('en-US');
  tl.fromTo(o,{v:from},{v:to,duration:d,ease:'expo.out',onUpdate:()=>{el.textContent=f(o.v);}},at); }
function punch(sel, at, s){ tl.fromTo(sel,{scale:s||1.06},{scale:1,duration:.45,ease:'expo.out'},at); }
"""

GL = """
function dec(b,T){const s=atob(b),u=new Uint8Array(s.length);for(let i=0;i<s.length;i++)u[i]=s.charCodeAt(i);return new T(u.buffer);}
const VS=`attribute vec3 aCol; attribute float aIn; attribute float aOut; attribute float aSize; attribute float aA;
uniform float uT; uniform float uPx; uniform float uBase; uniform float uSizeK; uniform float uPop; uniform float uMax; uniform float uNear; uniform vec3 uHot;
varying vec3 vC; varying float vA;
void main(){
  vec4 mv=modelViewMatrix*vec4(position,1.0);
  float a=smoothstep(aIn,aIn+0.2,uT)*(1.0-smoothstep(aOut,aOut+0.3,uT))*smoothstep(uNear,uNear*1.6,-mv.z);
  float dying=smoothstep(aOut-0.3,aOut,uT)*step(uT,aOut+0.3);
  float born=(1.0-smoothstep(aIn,aIn+0.7,uT))*step(aIn,uT)*uPop;
  vC=mix(aCol,uHot,clamp(max(dying,born),0.0,1.0)); vA=a*mix(0.45,1.0,aA);
  gl_Position=projectionMatrix*mv;
  gl_PointSize=(a<=0.0)?0.0:clamp(uPx*(uBase+aSize*uSizeK)/max(-mv.z,0.05),1.5,uMax);
}`;
const FS=`uniform float uOp; varying vec3 vC; varying float vA;
void main(){ vec2 d=gl_PointCoord-0.5; float r=dot(d,d)*4.0; if(r>1.0||vA<=0.003) discard; gl_FragColor=vec4(vC,vA*uOp*exp(-r*2.2)); }`;
function cloud(P,C,o){
  const n=P.length/3, g=new THREE.BufferGeometry();
  g.setAttribute('position',new THREE.BufferAttribute(P,3));
  g.setAttribute('aCol',new THREE.BufferAttribute(C,3,true));
  g.setAttribute('aIn',new THREE.BufferAttribute(o.aIn||new Float32Array(n).fill(-1),1));
  g.setAttribute('aOut',new THREE.BufferAttribute(o.aOut||new Float32Array(n).fill(1e6),1));
  g.setAttribute('aSize',new THREE.BufferAttribute(o.size||new Uint8Array(n),1,true));
  g.setAttribute('aA',new THREE.BufferAttribute(o.alpha||new Uint8Array(n).fill(255),1,true));
  const m=new THREE.ShaderMaterial({vertexShader:VS,fragmentShader:FS,transparent:true,depthWrite:false,
    uniforms:{uT:{value:0},uPx:{value:1080/(2*Math.tan(20*Math.PI/180))},uBase:{value:o.base||0.02},uSizeK:{value:o.sizeK||0},
      uPop:{value:o.pop||0},uMax:{value:o.max||12},uNear:{value:o.near||3},uHot:{value:new THREE.Color(0xFF6A2A)},uOp:{value:o.op||1}}});
  const p=new THREE.Points(g,m); p.frustumCulled=false; return p;
}
function view(id){
  const R=new THREE.WebGLRenderer({canvas:document.getElementById(id),antialias:true,preserveDrawingBuffer:true});
  R.setPixelRatio(1); R.setSize(1920,1080,false); R.setClearColor(0x100D0A,1);
  return {R, S:new THREE.Scene(), C:new THREE.PerspectiveCamera(40,16/9,0.05,300)};
}
function orbit(cam, az, el, dist, ty){ const a=az*Math.PI/180,e=el*Math.PI/180;
  cam.position.set(Math.sin(a)*Math.cos(e)*dist, ty+Math.sin(e)*dist, Math.cos(a)*Math.cos(e)*dist); cam.lookAt(0,ty,0); }
const ease=x=>x<.5?2*x*x:1-Math.pow(-2*x+2,2)/2;
function drive(dur, fn){ const c={t:0}; fn(0); tl.fromTo(c,{t:0},{t:dur,duration:dur,ease:'none',onUpdate:()=>fn(c.t)},0); }
"""


def words(text):
    return " ".join(f'<span class="w">{w}</span>' for w in text.split())


def esc(s):
    return s.replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;")


def tag(num, name, sid="tag"):
    return f'<div id="{sid}" class="tag"><b>{num}</b><span>{name}</span></div>'


def term(lines, sid="term"):
    out = []
    for i, (kind, text) in enumerate(lines):
        if kind == "$":
            out.append(f'<span id="{sid}-l{i}" class="ln"><span class="p">$ </span>{esc(text)}</span>')
        else:
            out.append(f'<span id="{sid}-l{i}" class="ln c">{esc(text)}</span>')
    return f'<div id="{sid}" class="term">{"".join(out)}</div>'


def scene(cid, beats, body, script, gl=False):
    html = f"""<template>
  <style>{CSS}</style>
  <div id="root" data-composition-id="{cid}" data-width="1920" data-height="1080">
    {body}
  </div>
  <script>{JS}{GL if gl else ""}
{script}
    window.__timelines["{cid}"] = tl;
  </script>
</template>
"""
    open(os.path.join(ROOT, "compositions", f"{cid}.html"), "w").write(html)
    return beats


SC = []  # (id, beats)

# ---------------------------------------------------------------------------- 1. hook
body = f"""
<video id="hook-v" class="clip full" src="assets/video/dancers.mp4" muted playsinline data-start="0" data-duration="{t(6)}" data-track-index="1" style="transform-origin:50% 0;transform:scale(1.4)"></video>
<img id="hook-p" class="clip full" src="assets/flip/f01.jpg" alt="" data-start="{t(6)}" data-duration="{t(6)}" data-track-index="1">
<div class="shadeB"></div>
<div id="hook-a" class="clip" data-start="0" data-duration="{t(6)}" data-track-index="3" style="position:absolute;left:192px;bottom:150px">
  <div class="h">{words("A VR game on a Quest 2.")}</div></div>
<div id="hook-b" class="clip" data-start="{t(6)}" data-duration="{t(6)}" data-track-index="3" style="position:absolute;left:192px;bottom:150px">
  <div class="h">{words("It started as")} <em>{words("one phone video.")}</em></div>
  <div class="note" style="position:relative;margin-top:26px;font-size:30px;color:#E1D2B0">Every step below: re-run for real.</div></div>
"""
script = f"""
wordsIn('#hook-a', .1);
tl.fromTo('#hook-p',{{scale:1.08}},{{scale:1,duration:{t(6)},ease:'power1.out'}},{t(6)});
wordsIn('#hook-b', {t(6)}+.05); fadeIn('#hook-b .note', {t(6.8)});
"""
SC.append(("hook", scene("hook", 12, body, script)))

# ---------------------------------------------------------------------------- 2. capture
N_FLIP = 20
step = t(0.5)
flips = "".join(
    f'<img id="cap-f{i+1:02d}" class="clip full" src="assets/flip/f{i+1:02d}.jpg" alt="" data-start="{round(t(1) + i*step,3)}" '
    f'data-duration="{step if i < N_FLIP-1 else round(t(12)-t(1)-i*step,3)}" data-track-index="1" style="z-index:{1+i}">'
    for i in range(N_FLIP))
flip_times = [((41 + 40*i) - 1) * 0.6 for i in range(N_FLIP)]
body = f"""
<img id="cap-f00" class="clip full" src="assets/flip/f01.jpg" alt="" data-start="0" data-duration="{t(1)}" data-track-index="1">
{flips}
<div class="shade" style="z-index:30"></div>
<div style="position:absolute;inset:0;z-index:40">
{tag("01", "Capture → frames")}
<div id="cap-h" class="h" style="position:absolute;left:192px;top:200px">{words("Walk around it.")}<br>{words("Slice the walk.")}</div>
<div class="stats" style="background:rgba(16,13,10,.8);padding:24px 30px 0 40px;top:100px;right:172px"><div id="cap-n" class="stat">0</div><div class="lab">frames · one every 0.6 s</div>
<div id="cap-ts" class="stat s">00:00</div><div class="lab">into the walk</div></div>
{term([("$", 'ffmpeg -i Temple.mp4 -an -vf "fps=5/3,scale=1600:-2:flags=lanczos" \\'), ("·", '       -q:v 2 01_frames_raw/raw_%04d.jpg'), ("#", "# 972 frames, 1600×900, JPEG q2")], "cap-t")}
</div>
"""
script = f"""
tagIn('#tag', .05); wordsIn('#cap-h', .15);
typeLine('#cap-t-l0', .5, .8); typeLine('#cap-t-l1', 1.3, .4); fadeIn('#cap-t-l2', {t(7)});
fadeIn('#cap-t', .4, .15);
count('#cap-n', {t(1)}, 0, 972, {t(10)});
const TS={json.dumps(flip_times)}; const tsEl=document.querySelector('#cap-ts');
const o={{i:0}}; tl.fromTo(o,{{i:0}},{{i:{N_FLIP-1},duration:{round(t(1)+(N_FLIP-1)*step,3)-t(1)},ease:'steps({N_FLIP-1})',onUpdate:()=>{{const s=TS[Math.round(o.i)];tsEl.textContent=String(Math.floor(s/60)).padStart(2,'0')+':'+String(Math.floor(s%60)).padStart(2,'0');}}}},{t(1)});
"""
SC.append(("capture", scene("capture", 12, body, script)))

# ---------------------------------------------------------------------------- 3. select
FR = json.loads(open(os.path.join(ROOT, "assets/data/frames.js")).read().split("=", 1)[1].rstrip(";\n"))
smax = max(f["s"] for f in FR)
cells = []
TW, TH, GAP = 192, 108, 12
x0, y0 = 192, 330
wins = sorted(set(f["w"] for f in FR))
for i, f in enumerate(FR):
    col = wins.index(f["w"]); row = [g["f"] for g in FR if g["w"] == f["w"]].index(f["f"])
    x = x0 + col * (TW + GAP + 6); y = y0 + row * (TH + 34)
    bar = int(TW * f["s"] / smax)
    cls = "keep" if f["k"] else "drop"
    cells.append(f'<div id="sel-c{i}" class="cell {cls}" style="left:{x}px;top:{y}px"><img src="assets/flip/sel_{f["f"][:-4]}.jpg" alt="">'
                 f'<div class="bar"><i id="sel-b{i}" style="width:{bar}px"></i></div><div class="sv" data-layout-ignore>{f["s"]:.0f}</div></div>')
sel_css = f"""<style>
.cell{{position:absolute;width:{TW}px;height:{TH}px}}
.cell img{{position:absolute;inset:0;width:{TW}px;height:{TH}px;object-fit:cover;outline:3px solid transparent;outline-offset:2px}}
.cell.keep img{{outline-color:var(--k,transparent)}}
.cell .bar{{position:absolute;left:0;top:{TH+8}px;width:{TW}px;height:6px;background:#2a221a}}
.cell .bar i{{position:absolute;left:0;top:0;height:6px;background:#B8A67F;transform-origin:0 50%}}
.cell.keep .bar i{{background:{HOT}}}
.cell .sv{{position:absolute;right:0;top:{TH+16}px;font-family:'JetBrains Mono';font-size:14px;color:{DIM}}}
.wl{{position:absolute;font-family:'JetBrains Mono';font-size:18px;color:{DIM};letter-spacing:.08em}}
</style>"""
wl = "".join(f'<div class="wl" data-layout-ignore style="left:{x0 + c*(TW+GAP+6)}px;top:{y0-30}px">WINDOW {w}</div>' for c, w in enumerate(wins))
kept_ids = [i for i, f in enumerate(FR) if f["k"]]
drop_ids = [i for i, f in enumerate(FR) if not f["k"]]
body = f"""{sel_css}
{tag("02", "Keep the sharpest")}
<div id="sel-h" class="h" style="position:absolute;left:192px;top:190px;font-size:56px">{words("1 frame per 1.8 s window: the sharpest.")}</div>
<div id="sel-g">{wl}{"".join(cells)}</div>
<div id="sel-r" style="position:absolute;left:192px;top:780px;display:flex;gap:80px;align-items:flex-end">
  <div><div id="sel-k" class="stat">972</div><div class="lab" style="margin-bottom:0">frames → kept</div></div>
  <div id="sel-nt" class="note" style="position:relative;font-size:28px;line-height:1.5;color:#E1D2B0">score = Laplacian variance<br>(how crisp the edges are)</div>
</div>
"""
script = f"""
tagIn('#tag', .05); wordsIn('#sel-h', .1);
tl.fromTo('#sel-g .wl',{{opacity:0}},{{opacity:1,duration:.2,stagger:.05}},.3);
tl.fromTo('.cell img',{{opacity:0,scale:.9}},{{opacity:1,scale:1,duration:.3,stagger:{{each:.03,from:'start'}},ease:'power2.out'}},.35);
tl.fromTo('.cell .bar i',{{scaleX:0}},{{scaleX:1,duration:.6,stagger:.02,ease:'expo.out'}},{t(4)});
tl.fromTo('.cell .sv',{{opacity:0}},{{opacity:1,duration:.2}},{t(5)});
tl.to({json.dumps(['#sel-c%d' % i for i in drop_ids])}.join(','),{{opacity:.22,duration:.35,ease:'power2.inOut'}},{t(7)});
tl.fromTo({json.dumps(['#sel-c%d img' % i for i in kept_ids])}.join(','),{{'--k':'rgba(217,102,43,0)'}},{{'--k':'rgba(217,102,43,1)',duration:.2}},{t(7)});
fadeIn('#sel-r', {t(4)}); count('#sel-k', {t(7)}, 972, 324, {t(3)});
"""
SC.append(("select", scene("select", 12, body, script)))

# ---------------------------------------------------------------------------- 4. colmap
D4 = t(24); T0, T1 = 1.2, t(19)
body = f"""
<canvas id="gl-colmap" class="gl"></canvas>
{tag("03", "Structure from motion · COLMAP 4.2")}
<div class="stats"><div id="cm-k" class="stat">0</div><div class="lab">frames registered / 431</div>
<div id="cm-p" class="stat s">0</div><div class="lab">3D points</div>
<div id="cm-e" class="stat s" style="color:{HOT}">0.53 px</div><div id="cm-el" class="lab">mean reprojection error</div></div>
<div id="cm-thumb" style="position:absolute;right:192px;bottom:150px;width:384px;height:216px;background-image:url(assets/img/colmap_strip.jpg);background-size:9216px 3888px;outline:2px solid {HOT}"></div>
<div id="cm-name" class="note" data-layout-ignore style="right:192px;bottom:120px;text-align:right">raw_0002.jpg</div>
{term([("$", "colmap feature_extractor --SiftExtraction.max_num_features 8192"), ("$", "colmap sequential_matcher --SequentialMatching.overlap 10"), ("$", "colmap mapper"), ("#", "# each frame: where was the camera? each match: a 3D point")], "cm-t")}
"""
script = f"""
tagIn('#tag', .05); fadeIn('#cm-t', .3, .15);
typeLine('#cm-t-l0', .4, .5); typeLine('#cm-t-l1', 1.0, .5); typeLine('#cm-t-l2', 1.6, .25); fadeIn('#cm-t-l3', 2.0);
fadeIn('#cm-e', {T1}+.1); fadeIn('#cm-el', {T1}+.1); punch('#cm-e', {T1}+.1, 1.25);
const V=view('gl-colmap'); const D=COLMAP, NC=D.nCams;
const K=dec(D.cams,Float32Array), P=dec(D.pts,Float32Array), Cc=dec(D.cols,Uint8Array), F=dec(D.first,Uint16Array);
const aIn=new Float32Array(F.length); for(let i=0;i<F.length;i++) aIn[i]={T0}+F[i]/NC*({T1}-{T0});
V.S.add(cloud(P,Cc,{{aIn,base:0.03,pop:1,max:6}}));
const fs=[], fa=[]; const v=(a,b,c)=>new THREE.Vector3(a,b,c);
for(let i=0;i<NC;i++){{ const o=i*9, C=v(K[o],K[o+1],K[o+2]), Fw=v(K[o+3],K[o+4],K[o+5]).normalize(), U=v(K[o+6],K[o+7],K[o+8]).normalize(), Rt=new THREE.Vector3().crossVectors(Fw,U).normalize();
  const d=.32, w=.19, h=.11, cs=[[1,1],[1,-1],[-1,-1],[-1,1]].map(([a,b])=>C.clone().addScaledVector(Fw,d).addScaledVector(Rt,a*w).addScaledVector(U,b*h));
  const segs=[[C,cs[0]],[C,cs[1]],[C,cs[2]],[C,cs[3]],[cs[0],cs[1]],[cs[1],cs[2]],[cs[2],cs[3]],[cs[3],cs[0]]];
  const ti={T0}+i/NC*({T1}-{T0}); for(const [p,q] of segs){{ fs.push(p.x,p.y,p.z,q.x,q.y,q.z); fa.push(ti,ti); }} }}
const lg=new THREE.BufferGeometry(); lg.setAttribute('position',new THREE.BufferAttribute(new Float32Array(fs),3)); lg.setAttribute('aIn',new THREE.BufferAttribute(new Float32Array(fa),1));
const lm=new THREE.ShaderMaterial({{transparent:true,depthWrite:false,uniforms:{{uT:{{value:0}},uSand:{{value:new THREE.Color(0xE8D5B0)}},uHot:{{value:new THREE.Color(0xFF6A2A)}}}},
  vertexShader:`attribute float aIn; uniform float uT; varying float vA; varying float vH; void main(){{ vA=smoothstep(aIn,aIn+0.12,uT); vH=1.0-smoothstep(aIn,aIn+0.9,uT); gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.0); }}`,
  fragmentShader:`uniform vec3 uSand; uniform vec3 uHot; varying float vA; varying float vH; void main(){{ if(vA<=0.0) discard; gl_FragColor=vec4(mix(uSand,uHot,vH), vA*(0.45+0.55*vH)); }}`}});
const L=new THREE.LineSegments(lg,lm); L.frustumCulled=false; V.S.add(L);
const sorted=Float32Array.from(F).sort(); const ub=k=>{{let lo=0,hi=sorted.length;while(lo<hi){{const m=(lo+hi)>>1; if(sorted[m]<=k) lo=m+1; else hi=m;}} return lo;}};
const kEl=document.querySelector('#cm-k'), pEl=document.querySelector('#cm-p'), th=document.querySelector('#cm-thumb'), nm=document.querySelector('#cm-name');
drive({D4}, t=>{{
  const u=Math.min(1,Math.max(0,(t-{T0})/({T1}-{T0}))), k=u*NC, i=Math.min(NC-1,Math.floor(k));
  V.S.children.forEach(o=>o.material.uniforms.uT.value=t);
  const q=ease(t/{D4}); orbit(V.C, -38+80*q, 30-8*q, 15.5-3.5*q, 0.6);
  V.R.render(V.S,V.C);
  kEl.textContent=Math.round(k); pEl.textContent=Math.round(u<=0?0:ub(k)*D.totalPts/D.nPts).toLocaleString('en-US');
  th.style.backgroundPosition=(-(i%24)*384)+'px '+(-Math.floor(i/24)*216)+'px'; nm.textContent=D.names[i]+'  ·  frame '+(i+1)+' of 431';
}});
"""
SC.append(("colmap", scene("colmap", 24, body, script, gl=True)))

# ---------------------------------------------------------------------------- 5. train
D5 = t(20); S0 = 2  # step 250 shows from the cut (it grows out of the COLMAP points); then one Brush export per beat
body = f"""
<canvas id="gl-train" class="gl"></canvas>
{tag("04", "Gaussian splatting · Brush 0.3")}
<div class="stats"><div id="tr-s" class="stat">0</div><div class="lab">training step</div>
<div id="tr-n" class="stat s">0</div><div class="lab">splats</div></div>
{term([("$", "brush brush_dataset/ --total-steps 3000 --export-every 250 --seed 42"), ("#", "# replay on this Mac: 3,000 steps in 5 min 44 s"), ("#", "# the real run: 30,000 steps → 1,000,000 splats in 45 min")], "tr-t")}
<div id="tr-cap" class="h" style="position:absolute;left:192px;top:200px;font-size:52px">{words("Points become soft 3D blobs,")}<br>{words("tuned until renders match the photos.")}</div>
"""
script = f"""
tagIn('#tag', .05); fadeIn('#tr-t', .3, .15); typeLine('#tr-t-l0', .4, .7); fadeIn('#tr-t-l1', 1.4); fadeIn('#tr-t-l2', {t(14)});
wordsIn('#tr-cap', .5); fadeOut('#tr-cap', {t(9)}, .3);
const V=view('gl-train'); const ST=TRAIN.steps; const clouds=ST.map(s=>{{ const c=cloud(dec(s.pts,Float32Array),dec(s.cols,Uint8Array),{{size:dec(s.size,Uint8Array),alpha:dec(s.alpha,Uint8Array),base:.01,sizeK:.3*1.6,max:12}}); c.visible=false; V.S.add(c); return c; }});
const sEl=document.querySelector('#tr-s'), nEl=document.querySelector('#tr-n'); const B={B};
drive({D5}, t=>{{
  const i=Math.max(0,Math.min(ST.length-1,Math.floor(t/B)-{S0}));
  const on=true;
  clouds.forEach((c,j)=>c.visible=on && j===i);
  const q=ease(t/{D5}); orbit(V.C, 42-54*q, 22+2*q, 12-3.5*q, 0.6);
  V.R.render(V.S,V.C);
  sEl.textContent=on? ST[i].step.toLocaleString('en-US') : '0'; nEl.textContent=on? ST[i].count.toLocaleString('en-US') : '0';
}});
for(let j=1;j<ST.length;j++) punch('#tr-s', ({S0}+j)*B, 1.08);
"""
SC.append(("train", scene("train", 20, body, script, gl=True)))

# ---------------------------------------------------------------------------- 6. clean
D6 = t(20)
CL = json.loads(open(os.path.join(ROOT, "assets/data/cleaning.js")).read().split("=", 1)[1].rstrip(";\n"))
stage_beats = [None, 6, 9, 12, 15]  # stage j's cut lands on this beat (stage 0 = the starting file)
rules = [("1,000,000 → crop to the site box", "886,147"),
         ("opacity < 0.02 removed", "862,030"),
         ("needles: longest/middle axis > 100", "843,168"),
         ("sky: everything above z = 2.4", "828,138"),
         ("cut to the building + ground layer", "717,109")]
rl = "".join(f'<div id="cl-r{j}" class="rule"><span class="rn">{c}</span><span class="rt">{esc(r)}</span></div>' for j, (r, c) in enumerate(rules))
body = f"""
<style>.rule{{display:flex;gap:22px;align-items:baseline;font-family:'JetBrains Mono';font-size:28px;color:{DIM};margin-bottom:10px;white-space:nowrap}}
.rule{{color:{SAND}}} .rule .rn{{display:inline-block;width:150px;text-align:right;font-weight:700;color:{HOT}}}</style>
<canvas id="gl-clean" class="gl"></canvas>
{tag("05", "Clean the splat · Python passes")}
<div class="stats"><div id="cl-n" class="stat">886,147</div><div class="lab">splats left</div></div>
<div id="cl-rules" style="position:absolute;left:192px;bottom:120px;background:rgba(16,13,10,.86);border:1px solid #4a3d2c;padding:20px 26px">{rl}</div>
<div class="note" data-layout-ignore style="right:192px;bottom:120px">drawn: 160,000-splat sample of temple_v01_crop.ply</div>
"""
st_times = [0] + [t(b) for b in stage_beats[1:]]
counts = [s["count"] for s in CL["stages"]]
script = f"""
tagIn('#tag', .05); fadeIn('#cl-rules', .3, .2);
const ST={json.dumps(st_times)}, CN={json.dumps(counts)};
tl.fromTo('#cl-r0',{{opacity:0,x:-20}},{{opacity:1,x:0,duration:.25}},.4);
for(let j=1;j<ST.length;j++){{ tl.fromTo('#cl-r'+j,{{opacity:0,x:-20}},{{opacity:1,x:0,duration:.25}},ST[j]-.3); count('#cl-n', ST[j]-.3, CN[j-1], CN[j], .7); }}
const V=view('gl-clean'); const D=CLEAN; const death=dec(D.death,Uint8Array); const aOut=new Float32Array(D.n);
for(let i=0;i<D.n;i++) aOut[i]= death[i]<ST.length && death[i]>0 ? ST[death[i]] : 1e6;
V.S.add(cloud(dec(D.pts,Float32Array),dec(D.cols,Uint8Array),{{aOut,size:dec(D.size,Uint8Array),alpha:dec(D.alpha,Uint8Array),base:.01,sizeK:.2*1.6,max:12}}));
drive({D6}, t=>{{ V.S.children[0].material.uniforms.uT.value=t; const q=ease(t/{D6}); orbit(V.C, -150+95*q, 20-4*q, 11.5-2*q, 0.4); V.R.render(V.S,V.C); }});
"""
SC.append(("clean", scene("clean", 20, body, script, gl=True)))

# ---------------------------------------------------------------------------- 7. model (Unity colliders + Blender)
a, bw, bv = 0, t(7), t(13)
body = f"""
<img id="md-col" class="clip full" src="assets/img/colliders.jpg" alt="" data-start="0" data-duration="{bw}" data-track-index="1">
<div id="md-wand" class="layer">
  <video id="md-ww" class="clip" src="assets/video/wand_wire.mp4" muted playsinline data-start="{bw}" data-duration="{round(bv-bw,3)}" data-track-index="2" style="position:absolute;left:-480px;top:0;width:1920px;height:1080px;clip-path:inset(0 480px 0 480px)"></video>
  <video id="md-ws" class="clip" src="assets/video/wand_shaded.mp4" muted playsinline data-start="{bw}" data-duration="{round(bv-bw,3)}" data-track-index="3" style="position:absolute;left:480px;top:0;width:1920px;height:1080px;clip-path:inset(0 480px 0 480px)"></video>
</div>
<div id="md-div" class="clip" data-start="{bw}" data-duration="{round(bv-bw,3)}" data-track-index="6" style="position:absolute;left:958px;top:0;width:4px;height:1080px;background:{HOT}"></div>
<video id="md-vw" class="clip full" src="assets/video/village_wire.mp4" muted playsinline data-start="{bv}" data-duration="{round(t(20)-bv,3)}" data-track-index="4"></video>
<video id="md-vs" class="clip full" src="assets/video/village_shaded.mp4" muted playsinline data-start="{bv}" data-duration="{round(t(20)-bv,3)}" data-track-index="5" style="z-index:5"></video>
<div class="shade" style="z-index:9"></div>
<div style="position:absolute;inset:0;z-index:10">
{tag("06", "Solid parts · Unity + Blender")}
<div id="md-a" class="clip" data-start="0" data-duration="{bw}" data-track-index="7" style="position:absolute;left:172px;top:190px;background:rgba(16,13,10,.82);padding:22px 30px">
  <div class="h" style="font-size:54px">{words("Splats look real,")}<br>{words("but you can't stand on them.")}</div>
  <div style="margin-top:34px"><span class="stat">9% → <span id="md-p">9</span>%</span><div class="lab">collider overlap with the scanned stone</div></div></div>
<div id="md-b" class="clip" data-start="{bw}" data-duration="{round(bv-bw,3)}" data-track-index="7" style="position:absolute;left:172px;top:190px;background:rgba(16,13,10,.82);padding:22px 30px">
  <div class="h" style="font-size:54px">{words("The wand: modelled in Blender.")}</div>
  <div class="lab" style="margin-top:20px">20 parts · 20,444 triangles · wireframe | shaded</div></div>
<div id="md-c" class="clip" data-start="{bv}" data-duration="{round(t(20)-bv,3)}" data-track-index="7" style="position:absolute;left:172px;top:190px;background:rgba(16,13,10,.82);padding:22px 30px">
  <div class="h" style="font-size:54px">{words("The village: 963 meshes.")}</div>
  <div class="lab" style="margin-top:20px">OpenStreetMap footprints → Bevel ×54 · Array ×25 · 92,208 triangles</div></div>
</div>
"""
script = f"""
tagIn('#tag', .05); wordsIn('#md-a', .15); count('#md-p', {t(3)}, 9, 74, {t(3)});
tl.fromTo('#md-col',{{scale:1.06}},{{scale:1,duration:{bw},ease:'power1.out'}},0);
wordsIn('#md-b', {bw}+.05); wordsIn('#md-c', {bv}+.05);
tl.fromTo('#md-vs',{{clipPath:'inset(0% 0% 0% 100%)'}},{{clipPath:'inset(0% 0% 0% 0%)',duration:{t(3)},ease:'power2.inOut'}},{bv}+{t(2)});
"""
SC.append(("model", scene("model", 20, body, script)))

# ---------------------------------------------------------------------------- 8. game (timelapse of the world)
cuts = [("video", "world_walk.mp4", 9, "Hill road → temple · timelapse ×6"),
        ("img", "rings.jpg", 2, "Fly with the wand"),
        ("img", "flight.jpg", 2, None),
        ("img", "freefly.jpg", 2, None),
        ("video", "dancers.mp4", 4, "The plaza wakes up"),
        ("video", "dj.mp4", 5, "The DJ drops the set")]
els, caps, beat = [], [], 0
for i, (k, src, nb, cap) in enumerate(cuts):
    s0, d0 = t(beat), round(t(beat + nb) - t(beat), 3)
    if k == "video":
        els.append(f'<video id="gm-v{i}" class="clip full" src="assets/video/{src}" muted playsinline data-start="{s0}" data-duration="{d0}" data-track-index="1"></video>')
    else:
        els.append(f'<img id="gm-v{i}" class="clip full" src="assets/img/{src}" alt="" data-start="{s0}" data-duration="{d0}" data-track-index="1">')
    if cap:
        span = nb + sum(c[2] for c in cuts[i+1:][:next((j for j, c in enumerate(cuts[i+1:]) if c[3]), len(cuts)-i-1)])
        caps.append(f'<div id="gm-c{i}" class="clip" data-start="{s0}" data-duration="{round(t(beat+span)-t(beat),3)}" data-track-index="3" style="position:absolute;left:192px;bottom:150px"><div class="h" style="font-size:54px">{words(cap)}</div></div>')
    beat += nb
body = f"""
{"".join(els)}
<div class="shadeB" style="z-index:5"></div>
<div style="position:absolute;inset:0;z-index:10">
{tag("07", "The game · Quest 2 capture")}
<div id="gm-rec" style="position:absolute;right:192px;top:120px;font-family:'JetBrains Mono';font-weight:700;font-size:28px;color:{SAND};letter-spacing:.12em"><span id="gm-dot" style="display:inline-block;width:16px;height:16px;border-radius:50%;background:#E5342A;margin-right:12px"></span>QUEST 2 · RECORDED</div>
{"".join(caps)}
</div>
"""
script = f"""
tagIn('#tag', .05);
tl.fromTo('#gm-dot',{{opacity:1}},{{opacity:.2,duration:{B},ease:'steps(1)',repeat:{int(24//2)-1},yoyo:true}},0);
{"".join(f"wordsIn('#gm-c{i}', {t(sum(c[2] for c in cuts[:i]))}+.04);" for i in range(len(cuts)) if cuts[i][3])}
{"".join(f"tl.fromTo('#gm-v{i}',{{scale:1.07}},{{scale:1,duration:{t(c[2])},ease:'power1.out'}},{t(sum(x[2] for x in cuts[:i]))});" for i, c in enumerate(cuts) if c[0]=='img')}
"""
SC.append(("game", scene("game", 24, body, script)))

# ---------------------------------------------------------------------------- 9. perf
rows = [("v8", "start: a test camera drew the scene twice", 6.6),
        ("v8.1", "removed the test camera", 16.5),
        ("v8.2", "lighter preset · 150,000 splats", 29.7),
        ("v8.6", "75,000 splats · per-version settings", 38.5)]
W0, X0, Y0, RH = 1100, 470, 330, 120
bars = "".join(f'<div class="pr" style="top:{Y0+i*RH}px"><div class="pv">{v}</div><div class="pb"><i id="pf-b{i}" style="width:{int(W0*fps/72)}px"></i></div>'
               f'<div id="pf-n{i}" class="pn" style="left:{X0+int(W0*fps/72)+18}px">{fps}</div><div class="pc">{esc(c)}</div></div>' for i, (v, c, fps) in enumerate(rows))
body = f"""
<style>.pr{{position:absolute;left:192px;width:1536px;height:{RH}px}}
.pv{{position:absolute;left:0;top:4px;font-family:'JetBrains Mono';font-weight:700;font-size:30px;color:{SAND}}}
.pb{{position:absolute;left:{X0-192}px;top:0;height:44px;width:{W0}px}}
.pb i{{position:absolute;left:0;top:0;height:44px;background:{HOT};border-radius:0 4px 4px 0;transform-origin:0 50%}}
.pn{{position:absolute;top:-4px;margin-left:-192px;font-family:'Archivo Black';font-size:44px;color:#F4E8CF}}
.pc{{position:absolute;left:{X0-192}px;top:52px;font-family:'JetBrains Mono';font-size:28px;color:#B8A67F}}</style>
{tag("08", "Performance · Quest 2, flight")}
<div id="pf-h" class="h" style="position:absolute;left:192px;top:190px;font-size:56px">{words("The splat was the bottleneck.")}</div>
{bars}
<div id="pf-tg" style="position:absolute;left:{X0+W0}px;top:{Y0-30}px;width:0;height:{RH*4}px;border-left:3px dashed #CDBB95"></div>
<div id="pf-tl" class="note" style="left:{X0+W0-560}px;top:{Y0+RH*4+4}px;width:548px;text-align:right;color:#E1D2B0;font-size:28px">target 72 FPS · not reached yet</div>
"""
script = f"""
tagIn('#tag', .05); wordsIn('#pf-h', .1); fadeIn('#pf-tg', .3); fadeIn('#pf-tl', .3);
tl.fromTo('.pr',{{opacity:0,x:-30}},{{opacity:1,x:0,duration:.3,stagger:{B},ease:'power3.out'}},{t(2)});
tl.fromTo('.pb i',{{scaleX:0}},{{scaleX:1,duration:.6,stagger:{B},ease:'expo.out'}},{t(2)});
{"".join(f"count('#pf-n{i}', {t(2)}+{i}*{B}, 0, {r[2]}, .6, 1);" for i, r in enumerate(rows))}
"""
SC.append(("perf", scene("perf", 12, body, script)))

# ---------------------------------------------------------------------------- 10. end
chain = ["phone video", "ffmpeg", "COLMAP", "Brush", "Python clean", "Blender", "Unity 6 · URP", "Quest 2"]
ch = "".join(f'<span class="ck">{esc(c)}</span>' + ('<span class="ca">→</span>' if i < len(chain)-1 else '') for i, c in enumerate(chain))
body = f"""
<style>.ck,.ca{{display:inline-block;font-family:'JetBrains Mono';font-weight:700;font-size:28px;color:{SAND};letter-spacing:.02em}} .ca{{color:{HOT};margin:0 12px}}</style>
<img id="end-bg" class="full" src="assets/img/finale.jpg" alt="" style="opacity:.28">
<div class="shade"></div>
<div style="position:absolute;left:192px;top:300px">
  <div id="end-h" class="h" style="font-size:120px;line-height:.95">{words("WAKE THE")}<br>{words("TEMPLE")}</div>
  <div id="end-c" style="margin-top:44px">{ch}</div>
  <div id="end-n" class="note" style="position:relative;margin-top:30px;font-size:28px;color:#E1D2B0">Re-run from stored data · every command in PIPELINE_LOG.md</div>
</div>
"""
script = f"""
tl.fromTo('#end-bg',{{scale:1.08}},{{scale:1,duration:{t(12)},ease:'power1.out'}},0);
wordsIn('#end-h', .1); tl.fromTo('#end-c .ck, #end-c .ca',{{opacity:0,y:12}},{{opacity:1,y:0,duration:.25,stagger:.09,ease:'power2.out'}},{t(2)});
fadeIn('#end-n', {t(4)});
"""
SC.append(("endcard", scene("endcard", 12, body, script)))

# ---------------------------------------------------------------------------- root
total = t(sum(b for _, b in SC))
hosts, at = [], 0
for cid, beats in SC:
    hosts.append(f'      <div id="{cid}" data-composition-id="{cid}" data-composition-src="compositions/{cid}.html" data-start="{t(at)}" '
                 f'data-duration="{round(t(at+beats)-t(at),3)}" data-track-index="1" data-track-kind="graphics" data-width="1920" data-height="1080"></div>')
    at += beats
game_start = t(sum(b for c, b in SC[:SC.index(("game", 24))]))
index = f"""<!doctype html>
<html lang="en" data-resolution="landscape">
  <head>
    <meta charset="UTF-8" />
    <meta name="viewport" content="width=1920, height=1080" />
    <script src="assets/vendor/gsap.min.js"></script>
    <script src="assets/vendor/three.min.js"></script>
    <script src="assets/data/colmap.js"></script>
    <script src="assets/data/training.js"></script>
    <script src="assets/data/cleaning.js"></script>
    <style>
      * {{ margin: 0; padding: 0; box-sizing: border-box; }}
      html, body {{ margin: 0; width: 1920px; height: 1080px; overflow: hidden; background: {INK}; }}
      #root {{ position: relative; width: 100%; height: 100%; }}
    </style>
  </head>
  <body>
    <div id="root" data-composition-id="main" data-start="0" data-duration="{total}" data-width="1920" data-height="1080">
{chr(10).join(hosts)}
      <audio id="music" class="clip" src="assets/audio/music.wav" data-start="0" data-duration="{total}" data-media-start="0.255" data-volume="0.9" data-track-index="10"></audio>
      <audio id="dj" class="clip" src="assets/audio/dj_drop.wav" data-start="{round(game_start + t(20) - 0.2, 3)}" data-duration="3.835" data-volume="1.3" data-track-index="11"></audio>
    </div>
    <script>
      const tl = gsap.timeline({{ paused: true }});
      window.__timelines["main"] = tl;
    </script>
  </body>
</html>
"""
open(os.path.join(ROOT, "index.html"), "w").write(index)
print("total", total, "s;", [(c, b) for c, b in SC])
