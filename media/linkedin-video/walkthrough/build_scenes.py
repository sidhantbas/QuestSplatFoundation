#!/usr/bin/env python3
"""Monitor-walkthrough film: one app window per step, one sentence per step, at most one number.
Screens are recreated from the real project files (renders, logs, data). 124 BPM grid, b = 60/124 s."""
import json, os

B = 60 / 124
def t(beats): return round(beats * B, 3)
ROOT = os.path.dirname(os.path.abspath(__file__))
os.makedirs(os.path.join(ROOT, "compositions"), exist_ok=True)
SAND, INK, HOT = "#E8D5B0", "#100D0A", "#D9662B"
WX, WY, WW, WH, TB = 320, 70, 1280, 720, 44     # window: left, top, content size, title bar
NSTEP = 9

CSS = f"""
#root{{position:absolute;inset:0;overflow:hidden;background:radial-gradient(120% 90% at 30% 20%,#3a2a1c 0%,#1d150e 45%,#0c0907 100%)}}
.menu{{position:absolute;left:0;top:0;width:1920px;height:34px;background:rgba(12,9,7,.82);display:flex;align-items:center;justify-content:space-between;padding:0 28px;font-family:'Inter';font-weight:600;font-size:18px;color:#d9cdb5}}
.menu .rec{{color:#f0e4c8;letter-spacing:.08em}} .menu .rec i{{display:inline-block;width:11px;height:11px;border-radius:50%;background:#E5342A;margin-right:10px;vertical-align:0}}
.win{{position:absolute;left:{WX}px;top:{WY}px;width:{WW}px;height:{WH+TB}px;border-radius:12px;overflow:hidden;background:#15110d;box-shadow:0 30px 80px rgba(0,0,0,.55),0 0 0 1px rgba(255,255,255,.08)}}
.bar{{position:absolute;left:0;top:0;width:{WW}px;height:{TB}px;background:#2a231c;display:flex;align-items:center;padding-left:18px;gap:9px}}
.bar i{{display:block;width:13px;height:13px;border-radius:50%;background:#5b4d3e}}
.bar span{{position:absolute;left:0;right:0;text-align:center;font-family:'Inter';font-weight:600;font-size:19px;color:#cbbd9f}}
.content{{position:absolute;left:0;top:{TB}px;width:{WW}px;height:{WH}px;overflow:hidden;background:{INK}}}
.content img.fill,.content video.fill{{position:absolute;left:0;top:0;width:{WW}px;height:{WH}px;object-fit:cover}}
canvas.gl{{position:absolute;left:0;top:0;width:{WW}px;height:{WH}px}}
.badge{{position:absolute;right:28px;top:24px;background:rgba(16,13,10,.86);border:1px solid #4a3d2c;border-radius:8px;padding:14px 22px;text-align:right}}
.badge .n{{font-family:'Archivo Black';font-size:48px;color:#F4E8CF;line-height:1;font-variant-numeric:tabular-nums;white-space:nowrap}}
.badge .l{{font-family:'JetBrains Mono';font-size:28px;color:#C9B994;margin-top:6px;white-space:nowrap}}
.cmd{{position:absolute;left:28px;bottom:24px;background:rgba(16,13,10,.9);border:1px solid #4a3d2c;border-radius:8px;padding:12px 20px;font-family:'JetBrains Mono';font-size:28px;color:{SAND};white-space:pre}}
.cmd b{{color:{HOT};font-weight:700}}
.cap{{position:absolute;left:{WX}px;top:{WY+TB+WH+34}px;display:flex;align-items:center;gap:24px;white-space:nowrap}}
.cap .k{{font-family:'JetBrains Mono';font-weight:800;font-size:28px;background:{HOT};color:{INK};padding:6px 14px;border-radius:4px}}
.cap .s{{font-family:'Archivo Black';font-size:46px;color:#F4E8CF;letter-spacing:-.005em}}
.w{{display:inline-block}}
#cur{{position:absolute;left:0;top:0;width:34px;height:48px;z-index:100}}
#ring{{position:absolute;left:-22px;top:-22px;width:44px;height:44px;border-radius:50%;border:3px solid {HOT};opacity:0}}
"""

JS = """
const tl = gsap.timeline({ paused: true });
function words(sel, at){ tl.fromTo(sel+' .w',{opacity:0,y:18},{opacity:1,y:0,duration:.3,stagger:.055,ease:'power3.out'},at); }
function fadeIn(sel, at, d){ tl.fromTo(sel,{opacity:0},{opacity:1,duration:d||.3,ease:'power2.out'},at); }
function winIn(sel, at){ tl.fromTo(sel,{opacity:0,scale:.94,y:24},{opacity:1,scale:1,y:0,duration:.45,ease:'expo.out'},at); }
function typeLine(sel, at, d){ const n=(document.querySelector(sel).textContent||'').length;
  tl.fromTo(sel,{clipPath:'inset(0% 100% 0% 0%)'},{clipPath:'inset(0% 0% 0% 0%)',duration:d||.8,ease:'steps('+Math.max(1,n)+')'},at); }
function count(sel, at, from, to, d){ const o={v:from}; const el=document.querySelector(sel);
  tl.fromTo(o,{v:from},{v:to,duration:d,ease:'power2.out',onUpdate:()=>{el.textContent=Math.round(o.v).toLocaleString('en-US');}},at); }
// cursor: moves are absolute screen positions; click = ring pulse
const CUR = document.querySelector('#curw');
function curPath(pts){ // pts: [[time, x, y, click?], ...]
  tl.set(CUR,{x:pts[0][1],y:pts[0][2]},0);
  for(let i=1;i<pts.length;i++){ const [at,x,y,c]=pts[i], d=Math.min(.7,Math.max(.25,at-pts[i-1][0]-.05));
    tl.to(CUR,{x,y,duration:d,ease:'power2.inOut'},at-d);
    if(c) tl.fromTo('#ring',{scale:.4,opacity:1},{scale:1.6,opacity:0,duration:.45,ease:'power2.out'},at); } }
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
    uniforms:{uT:{value:0},uPx:{value:720/(2*Math.tan(20*Math.PI/180))},uBase:{value:o.base||0.02},uSizeK:{value:o.sizeK||0},
      uPop:{value:o.pop||0},uMax:{value:o.max||10},uNear:{value:o.near||3},uHot:{value:new THREE.Color(0xFF6A2A)},uOp:{value:o.op||1}}});
  const p=new THREE.Points(g,m); p.frustumCulled=false; return p;
}
function view(id){
  const R=new THREE.WebGLRenderer({canvas:document.getElementById(id),antialias:true,preserveDrawingBuffer:true});
  R.setPixelRatio(1); R.setSize(%(W)d,%(H)d,false); R.setClearColor(0x100D0A,1);
  return {R, S:new THREE.Scene(), C:new THREE.PerspectiveCamera(40,16/9,0.05,300)};
}
function orbit(cam, az, el, dist, ty){ const a=az*Math.PI/180,e=el*Math.PI/180;
  cam.position.set(Math.sin(a)*Math.cos(e)*dist, ty+Math.sin(e)*dist, Math.cos(a)*Math.cos(e)*dist); cam.lookAt(0,ty,0); }
const ease=x=>x<.5?2*x*x:1-Math.pow(-2*x+2,2)/2;
function drive(dur, fn){ const c={t:0}; fn(0); tl.fromTo(c,{t:0},{t:dur,duration:dur,ease:'none',onUpdate:()=>fn(c.t)},0); }
""" % {"W": WW, "H": WH}


def words(text):
    return " ".join(f'<span class="w">{w}</span>' for w in text.split())


def esc(s):
    return s.replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;")


def window(title, inner, wid="win", style=""):
    return (f'<div id="{wid}" class="win" style="{style}"><div class="bar"><i></i><i></i><i></i><span data-layout-ignore>{esc(title)}</span></div>'
            f'<div class="content">{inner}</div></div>')


def menu(step):
    left = "Wake the Temple" + (f"  ·  step {step} of {NSTEP}" if step else "")
    return (f'<div class="menu" data-layout-ignore><span>{left}</span><span class="rec"><i></i>TIMELAPSE</span></div>')


def caption(step, text):
    return f'<div id="cap" class="cap"><span class="k">STEP {step}</span><span class="s">{words(text)}</span></div>'


def cmd(text, cid="cmd"):
    return f'<div id="{cid}" class="cmd"><b>$ </b><span id="{cid}-t">{esc(text)}</span></div>'


def badge(num, label, bid="badge"):
    return f'<div id="{bid}" class="badge"><div id="{bid}-n" class="n">{num}</div><div class="l">{esc(label)}</div></div>'


CURSOR = ('<div id="curw" style="position:absolute;left:0;top:0;z-index:100"><div id="ring"></div>'
          '<svg id="cur" viewBox="0 0 26 38"><path d="M1 1 L1 30 L8 23 L13 35 L18 33 L13 21 L23 21 Z" fill="#fff" stroke="#111" stroke-width="2" stroke-linejoin="round"/></svg></div>')


def scene(cid, beats, step, body, script, gl=False, cur=True):
    html = f"""<template>
  <style>{CSS}</style>
  <div id="root" data-composition-id="{cid}" data-width="1920" data-height="1080">
    {menu(step)}
    {body}
    {CURSOR if cur else ''}
  </div>
  <script>{JS}{GL if gl else ""}
{script}
    window.__timelines["{cid}"] = tl;
  </script>
</template>
"""
    open(os.path.join(ROOT, "compositions", f"{cid}.html"), "w").write(html)
    return beats


def cx(x): return WX + x          # content coords -> screen
def cy(y): return WY + TB + y

SC = []

# 0 intro ---------------------------------------------------------------------
body = f"""
<div id="in-h" style="position:absolute;left:0;right:0;top:380px;text-align:center">
  <div style="font-family:'Archivo Black';font-size:92px;line-height:1.05;color:#F4E8CF">How a phone video<br><span id="in-l2" style="color:{HOT}">{words("became a VR game")}</span></div>
  <div id="in-s" style="margin-top:34px;font-family:'JetBrains Mono';font-size:30px;color:#C9B994">9 steps · sped up</div>
</div>"""
script = "words('#in-l2', .2); fadeIn('#in-s', 1.2);"
SC.append(("intro", scene("intro", 8, 0, body, script, cur=False)))

# 1 capture --------------------------------------------------------------------
N = 20; st = t(0.5)
flips = "".join(f'<img id="c1-f{i}" class="clip fill" src="assets/flip/f{i+1:02d}.jpg" alt="" data-start="{round(t(1.5)+i*st,3)}" '
                f'data-duration="{st if i < N-1 else round(t(12)-t(1.5)-i*st,3)}" data-track-index="1" style="z-index:{2+i}">' for i in range(N))
inner = f'<img id="c1-p" class="clip fill" src="assets/flip/f01.jpg" alt="" data-start="0" data-duration="{t(1.5)}" data-track-index="1">{flips}'
body = window("Temple.mp4", inner) + caption(1, "Film a slow walk around the building.")
script = f"winIn('#win', 0); words('#cap', .3); curPath([[0,1500,900],[{t(1.4)},{cx(640)},{cy(360)},1],[{t(4)},{cx(1180)},{cy(690)}]]);"
SC.append(("capture", scene("capture", 12, 1, body, script)))

# 2 frames ---------------------------------------------------------------------
FR = json.loads(open(os.path.join(ROOT, "assets/data/frames.js")).read().split("=", 1)[1].rstrip(";\n"))
wins = sorted(set(f["w"] for f in FR))
TW, TH = 144, 81; gx = (WW - (8*TW + 7*10)) // 2; gy = 190
cells = []
for i, f in enumerate(FR):
    c = wins.index(f["w"]); r = [g["f"] for g in FR if g["w"] == f["w"]].index(f["f"])
    cells.append(f'<img id="c2-{i}" class="th {"keep" if f["k"] else "drop"}" src="assets/flip/sel_{f["f"][:-4]}.jpg" alt="" '
                 f'style="left:{gx + c*(TW+10)}px;top:{gy + r*(TH+10)}px">')
inner = f"""<style>.th{{position:absolute;width:{TW}px;height:{TH}px;object-fit:cover;border-radius:4px;outline:3px solid transparent;outline-offset:2px}}</style>
{''.join(cells)}
<div id="c2-g" style="position:absolute;left:{gx}px;top:{gy+3*(TH+10)+26}px;font-family:'JetBrains Mono';font-size:28px;color:#C9B994">each column = 3 frames in a row · keep the sharpest</div>
{badge("972", "frames")}
{cmd("ffmpeg -i Temple.mp4 -vf fps=5/3 raw_%04d.jpg")}"""
keep = ",".join(f"#c2-{i}" for i, f in enumerate(FR) if f["k"]); drop = ",".join(f"#c2-{i}" for i, f in enumerate(FR) if not f["k"])
body = window("Terminal — 01_frames_raw", inner) + caption(2, "Cut it into photos. Keep the sharpest.")
script = f"""winIn('#win', 0); words('#cap', .3); fadeIn('#cmd', .3, .15); typeLine('#cmd-t', .5, .9);
tl.fromTo('.th',{{opacity:0,scale:.85}},{{opacity:1,scale:1,duration:.25,stagger:.035,ease:'power2.out'}},1.5);
fadeIn('#badge', 1.5); count('#badge-n', 1.5, 0, 972, {t(4)});
fadeIn('#c2-g', {t(5)});
tl.to('{drop}',{{opacity:.18,duration:.35}},{t(7)}); tl.to('{keep}',{{outlineColor:'{HOT}',duration:.2}},{t(7)});
count('#badge-n', {t(7)}, 972, 324, {t(2.5)}); tl.set('#badge .l',{{textContent:'sharpest kept'}},{t(7)});
curPath([[0,{cx(1180)},{cy(690)}],[.45,{cx(300)},{cy(672)},1],[{t(6.6)},{cx(gx+TW*1.5)},{cy(gy+TH*2)},1],[{t(10)},{cx(900)},{cy(560)}]]);"""
SC.append(("frames", scene("frames", 12, 2, body, script)))

# 3 colmap ---------------------------------------------------------------------
D3 = t(20); T0, T1 = 1.0, t(16)
inner = f'<canvas id="gl3" class="gl"></canvas>{badge("0", "cameras placed")}{cmd("colmap mapper")}'
body = window("COLMAP — sparse reconstruction", inner) + caption(3, "Match photos to find where each was taken.")
script = f"""winIn('#win', 0); words('#cap', .3); fadeIn('#cmd', .2, .15); typeLine('#cmd-t', .35, .35); fadeIn('#badge', {T0});
curPath([[0,{cx(900)},{cy(560)}],[.75,{cx(270)},{cy(672)},1],[{t(9)},{cx(760)},{cy(330)}],[{t(17)},{cx(1000)},{cy(420)}]]);
const V=view('gl3'); const D=COLMAP, NC=D.nCams;
const K=dec(D.cams,Float32Array), P=dec(D.pts,Float32Array), Cc=dec(D.cols,Uint8Array), F=dec(D.first,Uint16Array);
const aIn=new Float32Array(F.length); for(let i=0;i<F.length;i++) aIn[i]={T0}+F[i]/NC*({T1}-{T0});
V.S.add(cloud(P,Cc,{{aIn,base:0.03,pop:1,max:5}}));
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
const kEl=document.querySelector('#badge-n');
drive({D3}, t=>{{ const u=Math.min(1,Math.max(0,(t-{T0})/({T1}-{T0})));
  V.S.children.forEach(o=>o.material.uniforms.uT.value=t);
  const q=ease(t/{D3}); orbit(V.C, -38+80*q, 30-8*q, 15-3.5*q, 0.6); V.R.render(V.S,V.C);
  kEl.textContent=Math.round(u*NC); }});"""
SC.append(("colmap", scene("colmap", 20, 3, body, script, gl=True)))

# 4 brush ----------------------------------------------------------------------
D4 = t(16)
inner = f'<canvas id="gl4" class="gl"></canvas>{badge("250", "training step")}{cmd("brush temple/ --total-steps 3000")}'
body = window("Brush — training", inner) + caption(4, "Grow 3D blobs until they match the photos.")
script = f"""winIn('#win', 0); words('#cap', .3); fadeIn('#cmd', .2, .15); typeLine('#cmd-t', .35, .6); fadeIn('#badge', .2);
curPath([[0,{cx(1000)},{cy(420)}],[.9,{cx(560)},{cy(672)},1],[{t(10)},{cx(1150)},{cy(140)}]]);
const V=view('gl4'); const ST=TRAIN.steps; const B={B};
const cl=ST.map(s=>{{ const c=cloud(dec(s.pts,Float32Array),dec(s.cols,Uint8Array),{{size:dec(s.size,Uint8Array),alpha:dec(s.alpha,Uint8Array),base:.01,sizeK:.3*1.6,max:9}}); c.visible=false; V.S.add(c); return c; }});
const sEl=document.querySelector('#badge-n');
drive({D4}, t=>{{ const i=Math.max(0,Math.min(ST.length-1,Math.floor(t/B)-2)); cl.forEach((c,j)=>c.visible=j===i);
  const q=ease(t/{D4}); orbit(V.C, 42-54*q, 22+2*q, 12-3.5*q, 0.6); V.R.render(V.S,V.C); sEl.textContent=ST[i].step.toLocaleString('en-US'); }});"""
SC.append(("brush", scene("brush", 16, 4, body, script, gl=True)))

# 5 clean ----------------------------------------------------------------------
D5 = t(16)
CL = json.loads(open(os.path.join(ROOT, "assets/data/cleaning.js")).read().split("=", 1)[1].rstrip(";\n"))
counts = [s["count"] for s in CL["stages"]]
stb = [0, 3, 6, 9, 12]
inner = f'<canvas id="gl5" class="gl"></canvas>{badge(f"{counts[0]:,}", "splats")}{cmd("python clean_splat.py opacity --min 0.02")}'
body = window("Python — clean_splat.py", inner) + caption(5, "Delete the floaters and the sky.")
script = f"""winIn('#win', 0); words('#cap', .3); fadeIn('#cmd', .2, .15); typeLine('#cmd-t', .35, .7); fadeIn('#badge', .2);
const ST={json.dumps([t(b) for b in stb])}, CN={json.dumps(counts)};
for(let j=1;j<ST.length;j++) count('#badge-n', ST[j]-.3, CN[j-1], CN[j], .7);
curPath([[0,{cx(1150)},{cy(140)}],[.9,{cx(620)},{cy(672)},1],[{t(6)},{cx(640)},{cy(300)}],[{t(13)},{cx(1100)},{cy(500)}]]);
const V=view('gl5'); const D=CLEAN; const death=dec(D.death,Uint8Array); const aOut=new Float32Array(D.n);
for(let i=0;i<D.n;i++) aOut[i]= death[i]<ST.length && death[i]>0 ? ST[death[i]] : 1e6;
V.S.add(cloud(dec(D.pts,Float32Array),dec(D.cols,Uint8Array),{{aOut,size:dec(D.size,Uint8Array),alpha:dec(D.alpha,Uint8Array),base:.01,sizeK:.2*1.6,max:9}}));
drive({D5}, t=>{{ V.S.children[0].material.uniforms.uT.value=t; const q=ease(t/{D5}); orbit(V.C, -150+95*q, 20-4*q, 11.5-2*q, 0.4); V.R.render(V.S,V.C); }});"""
SC.append(("clean", scene("clean", 16, 5, body, script, gl=True)))

# 6 colliders ------------------------------------------------------------------
inner = f'<img id="c6" class="fill" src="assets/img/colliders.jpg" alt="">{badge("9%", "fit to the stone")}'
body = window("Unity — Temple scene", inner) + caption(6, "Add invisible floors and walls to stand on.")
script = f"""winIn('#win', 0); words('#cap', .3); fadeIn('#badge', {t(2)});
tl.fromTo('#c6',{{scale:1.08}},{{scale:1,duration:{t(12)},ease:'power1.out'}},0);
const o={{v:9}}, el=document.querySelector('#badge-n'); tl.fromTo(o,{{v:9}},{{v:74,duration:{t(4)},ease:'power2.out',onUpdate:()=>el.textContent=Math.round(o.v)+'%'}},{t(4)});
curPath([[0,{cx(1100)},{cy(500)}],[{t(2.5)},{cx(700)},{cy(520)},1],[{t(8)},{cx(420)},{cy(420)},1]]);"""
SC.append(("colliders", scene("colliders", 12, 6, body, script)))

# 7 blender --------------------------------------------------------------------
b2 = t(7)
inner1 = (f'<video id="c7-ws" class="clip" src="assets/video/wand_shaded.mp4" muted playsinline data-start="0" data-duration="{b2}" data-track-index="1" '
          f'style="position:absolute;left:-320px;top:0;width:{WW}px;height:{WH}px;clip-path:inset(0 320px 0 320px)"></video>'
          f'<video id="c7-ww" class="clip" src="assets/video/wand_wire.mp4" muted playsinline data-start="0" data-duration="{b2}" data-track-index="2" '
          f'style="position:absolute;left:320px;top:0;width:{WW}px;height:{WH}px;clip-path:inset(0 320px 0 320px)"></video>')
inner2 = (f'<video id="c7-vw" class="clip fill" src="assets/video/village_wire.mp4" muted playsinline data-start="{b2}" data-duration="{round(t(16)-b2,3)}" data-track-index="3"></video>'
          f'<video id="c7-vs" class="clip fill" src="assets/video/village_shaded.mp4" muted playsinline data-start="{b2}" data-duration="{round(t(16)-b2,3)}" data-track-index="4" style="z-index:2"></video>')
body = (window("Blender — wand.blend", inner1) + window("Blender — village.blend", inner2, "win2", "opacity:0")
        + caption(7, "Model the wand and the village in Blender."))
script = f"""winIn('#win', 0); words('#cap', .3); winIn('#win2', {b2});
tl.fromTo('#c7-vs',{{clipPath:'inset(0% 0% 0% 100%)'}},{{clipPath:'inset(0% 0% 0% 0%)',duration:{t(3)},ease:'power2.inOut'}},{b2}+{t(3)});
curPath([[0,{cx(420)},{cy(420)}],[{t(2)},{cx(640)},{cy(300)},1],[{b2}-.2,{cx(1000)},{cy(-20)},1],[{b2}+{t(3)},{cx(1240)},{cy(360)},1],[{b2}+{t(6)},{cx(660)},{cy(380)}]]);"""
SC.append(("blender", scene("blender", 16, 7, body, script)))

# 8 quest ----------------------------------------------------------------------
cuts = [("video", "world_walk.mp4", 6), ("video", "town_flight.mp4", 12), ("video", "dancers.mp4", 3), ("video", "dj.mp4", 3)]   # town_flight = wakethetemple.mov 3:00-3:21 at 3.6x
els, beat = [], 0
for i, (k, src, nb) in enumerate(cuts):
    s0, d0 = t(beat), round(t(beat+nb)-t(beat), 3)
    if k == "video":
        crop = ' style="transform-origin:50% 0;transform:scale(1.4)"' if src == "dancers.mp4" else ""   # hides the in-game volume overlay
        els.append(f'<video id="c8-{i}" class="clip fill" src="assets/video/{src}" muted playsinline data-start="{s0}" data-duration="{d0}" data-track-index="1"{crop}></video>')
    else:
        els.append(f'<img id="c8-{i}" class="clip fill" src="assets/img/{src}" alt="" data-start="{s0}" data-duration="{d0}" data-track-index="1">')
    beat += nb
body = window("Quest 2 — casting", "".join(els)) + caption(8, "Build it to the Quest 2 and play.")
script = f"""winIn('#win', 0); words('#cap', .3);
curPath([[0,{cx(660)},{cy(380)}],[.8,{cx(1230)},{cy(680)}]]);"""
SC.append(("quest", scene("quest", 24, 8, body, script)))

# 9 perf -----------------------------------------------------------------------
rows = [("v8", 6.6), ("v8.1", 16.5), ("v8.2", 29.7), ("v8.6", 38.5)]
BW, BX, BY, RH = 820, 200, 170, 110
bars = "".join(f'<div class="pr" style="top:{BY+i*RH}px"><div class="pv">{v}</div><div class="pb"><i style="width:{int(BW*f/72)}px"></i></div>'
               f'<div id="pn{i}" class="pn" style="left:{BX+int(BW*f/72)+18}px">{f}</div></div>' for i, (v, f) in enumerate(rows))
inner = f"""<style>.pr{{position:absolute;left:0;width:{WW}px;height:{RH}px}}
.pv{{position:absolute;left:70px;top:6px;font-family:'JetBrains Mono';font-weight:700;font-size:30px;color:{SAND}}}
.pb{{position:absolute;left:{BX}px;top:0;height:54px;width:{BW}px}} .pb i{{position:absolute;left:0;top:0;height:54px;background:{HOT};border-radius:0 5px 5px 0;transform-origin:0 50%}}
.pn{{position:absolute;top:2px;font-family:'Archivo Black';font-size:44px;color:#F4E8CF}}</style>
<div style="position:absolute;left:70px;top:60px;font-family:'JetBrains Mono';font-size:28px;color:#C9B994">frames per second while flying</div>
{bars}
<div style="position:absolute;left:{BX+BW}px;top:{BY-20}px;height:{RH*4}px;border-left:3px dashed #CDBB95"></div>
<div style="position:absolute;left:{BX+BW-300}px;top:{BY+RH*4}px;width:290px;text-align:right;font-family:'JetBrains Mono';font-size:28px;color:#E1D2B0">goal: 72</div>"""
body = window("Profiler — Quest 2", inner) + caption(9, "Find the slow part. Make it faster.")
script = f"""winIn('#win', 0); words('#cap', .3);
tl.fromTo('.pr',{{opacity:0}},{{opacity:1,duration:.25,stagger:{B}}},{t(2)}); tl.fromTo('.pb i',{{scaleX:0}},{{scaleX:1,duration:.6,stagger:{B},ease:'expo.out'}},{t(2)});
curPath([[0,{cx(1230)},{cy(680)}],[{t(2)},{cx(900)},{cy(520)},1]]);"""
SC.append(("perf", scene("perf", 12, 9, body, script)))

# 10 end -----------------------------------------------------------------------
body = f"""
<div id="e-h" style="position:absolute;left:0;right:0;top:340px;text-align:center">
  <div style="font-family:'Archivo Black';font-size:120px;line-height:1;color:#F4E8CF">{words("WAKE THE TEMPLE")}</div>
  <div id="e-s" style="margin-top:36px;font-family:'JetBrains Mono';font-size:32px;color:{SAND}">phone video → COLMAP → Brush → Blender → Unity → Quest 2</div>
  <div id="e-n" style="margin-top:26px;font-family:'JetBrains Mono';font-size:28px;color:#A8987A">screens recreated from the real project files</div>
</div>"""
script = f"words('#e-h', .1); fadeIn('#e-s', {t(2)}); fadeIn('#e-n', {t(4)});"
SC.append(("endcard", scene("endcard", 12, 0, body, script, cur=False)))

# root -------------------------------------------------------------------------
total = t(sum(b for _, b in SC)); hosts, at = [], 0
for cid, beats in SC:
    hosts.append(f'      <div id="{cid}" data-composition-id="{cid}" data-composition-src="compositions/{cid}.html" data-start="{t(at)}" '
                 f'data-duration="{round(t(at+beats)-t(at),3)}" data-track-index="1" data-track-kind="graphics" data-width="1920" data-height="1080"></div>')
    at += beats
open(os.path.join(ROOT, "index.html"), "w").write(f"""<!doctype html>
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
    </div>
    <script>
      const tl = gsap.timeline({{ paused: true }});
      window.__timelines["main"] = tl;
    </script>
  </body>
</html>
""")
print("total", total, [(c, b) for c, b in SC])
