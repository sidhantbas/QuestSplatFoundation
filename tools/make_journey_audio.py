# Original audio for the wand journey (all synthesised / macOS `say`, no third-party samples).
#   python tools/make_journey_audio.py Assets/Audio/Journey
# music_loop_124.wav  8 bars of house at 124 BPM in A minor (kick, clap, hats, offbeat bass, chord stabs, pluck),
#                     seamless loop (tails wrapped to the start).
# dj_*.wav            DJ voice lines (say -v Daniel) with a PA-style slap echo.
# wind_loop.wav       filtered noise for flight; wand_chime.wav  sparkle on grab / landing.
import sys, os, subprocess, tempfile, numpy as np
from scipy.signal import butter, sosfilt
from scipy.io import wavfile
out = sys.argv[1]; SR = 44100; BPM = 124; BEAT = 60 / BPM; BAR = 4 * BEAT; BARS = 8
N = int(round(BARS * BAR * SR)); rng = np.random.default_rng(7)
def lp(x, f, o=2): return sosfilt(butter(o, f, 'low', fs=SR, output='sos'), x)
def hp(x, f, o=2): return sosfilt(butter(o, f, 'high', fs=SR, output='sos'), x)
def bp(x, a, b, o=2): return sosfilt(butter(o, [a, b], 'band', fs=SR, output='sos'), x)
def env(n, a, d): t = np.arange(n) / SR; return np.minimum(t / max(a, 1e-4), 1) * np.exp(-t / d)
def saw(f, n, ph=0): t = np.arange(n) / SR; return 2 * ((f * t + ph) % 1) - 1
def note(m): return 440 * 2 ** ((m - 69) / 12)
L = np.zeros(N + SR * 2); R = np.zeros_like(L)
def put(sig, t, pan=0.0, g=1.0):
    i = int(round(t * SR)); n = len(sig); gl, gr = g * np.sqrt(0.5 * (1 - pan)), g * np.sqrt(0.5 * (1 + pan))
    L[i:i + n] += sig * gl; R[i:i + n] += sig * gr
# drums
kn = int(0.45 * SR); tk = np.arange(kn) / SR
kick = np.sin(2 * np.pi * np.cumsum(45 + 95 * np.exp(-tk / 0.035)) / SR) * np.exp(-tk / 0.18); kick[:60] += rng.normal(0, 0.3, 60)
clap = sum(np.pad(bp(rng.normal(0, 1, int(0.2 * SR)), 900, 3200) * env(int(0.2 * SR), 0.001, 0.05 if k == 3 else 0.008), (int(k * 0.011 * SR), int(0.06 * SR)))[:int(0.25 * SR)] for k in range(4))
ohat = hp(rng.normal(0, 1, int(0.22 * SR)), 7000) * env(int(0.22 * SR), 0.002, 0.07)
chat = hp(rng.normal(0, 1, int(0.05 * SR)), 8000) * env(int(0.05 * SR), 0.001, 0.012)
chords = [(57, 60, 64), (53, 57, 60), (48, 52, 55), (55, 59, 62)]      # Am F C G
bassn = [33, 29, 36, 31]
kicks = []
for bar in range(BARS):
    t0 = bar * BAR; ch = chords[(bar // 2) % 4] if bar >= 0 else chords[0]; ch = chords[bar % 4]
    for b in range(4):
        tb = t0 + b * BEAT; put(kick, tb, 0, 0.95); kicks.append(tb)
        put(ohat, tb + BEAT / 2, 0.25, 0.22)
        for s in (0.25, 0.75): put(chat, tb + s * BEAT, -0.3, 0.12)
        if b in (1, 3): put(clap, tb, 0.05, 0.45)
        # offbeat bass
        n = int(BEAT / 2 * SR); f = note(bassn[bar % 4]); bs = lp(saw(f, n) + 0.5 * np.sin(2 * np.pi * f / 2 * np.arange(n) / SR), 420) * env(n, 0.005, 0.12)
        put(bs, tb + BEAT / 2, 0, 0.55)
    # chord stabs on the "and" of 1 and 3, plus 4-and
    for s in (0.5, 2.5, 3.5):
        n = int(0.35 * SR); st = sum(saw(note(m), n, 0.0) + saw(note(m) * 1.006, n, 0.3) for m in ch)
        st = lp(st, 1800 + 900 * ((bar % 2)), 2) * env(n, 0.004, 0.11) / 4
        put(st, t0 + s * BEAT, -0.45, 0.32); put(st, t0 + s * BEAT + 0.012, 0.45, 0.32)
    # pluck arp (16ths), bars 5-8 only so the loop builds
    if bar >= 4:
        arp = [ch[0] + 12, ch[1] + 12, ch[2] + 12, ch[1] + 24]
        for k in range(16):
            n = int(0.18 * SR); f = note(arp[k % 4]); pl = lp(saw(f, n) * 0.6 + np.sin(2 * np.pi * 2 * f * np.arange(n) / SR) * 0.3, 2600) * env(n, 0.002, 0.06)
            put(pl, t0 + k * BEAT / 4, 0.6 * np.sin(k), 0.16)
# wrap the tail into the start for a seamless loop
L[:SR * 2] += L[N:N + SR * 2]; R[:SR * 2] += R[N:N + SR * 2]; L, R = L[:N], R[:N]
# sidechain pump from the kick
t = np.arange(N) / SR; ph = (t % BEAT) / BEAT; pump = 0.55 + 0.45 * np.minimum(ph / 0.35, 1) ** 1.5
kickonly = np.zeros(N)
for tb in kicks: i = int(round(tb * SR)); kickonly[i:i + kn] += kick[:max(0, min(kn, N - i))] * 0.95
L = (L - kickonly * 0.707) * pump + kickonly * 0.707; R = (R - kickonly * 0.707) * pump + kickonly * 0.707
mix = np.stack([L, R], 1); mix = np.tanh(mix * 1.3) / np.tanh(1.3); mix *= 0.89 / np.abs(mix).max()
wavfile.write(f'{out}/music_loop_124.wav', SR, (mix * 32767).astype(np.int16))
print('music', round(N / SR, 3), 's =', BARS, 'bars')

# DJ lines
lines = {'dj_call': "Hey! You! Up on the meadow! Yes, you! The party at the temple of music is starting, and we need you here!",
         'dj_grab': "Grab the magic wand in front of you!",
         'dj_fly': "That's it! Hold the trigger to fly. Follow the music!",
         'dj_welcome': "Welcome to the temple of music! Make some noise!"}
tmp = tempfile.mkdtemp(dir=os.environ.get('TMPD', None))
for k, s in lines.items():
    a = f'{tmp}/{k}.aiff'; w = f'{tmp}/{k}.wav'
    subprocess.run(['say', '-v', 'Daniel', '-r', '190', '-o', a, s], check=True)
    subprocess.run(['afconvert', '-f', 'WAVE', '-d', 'LEI16@44100', '-c', '1', a, w], check=True)
    sr, x = wavfile.read(w); x = x.astype(np.float32) / 32768
    x = bp(x, 180, 6500); x = np.tanh(x * 2.2) / np.tanh(2.2)                    # PA horn: band-limited, a little driven
    y = np.zeros(len(x) + int(0.9 * SR)); y[:len(x)] += x
    for d, g in ((0.11, 0.35), (0.24, 0.2), (0.40, 0.1)): i = int(d * SR); y[i:i + len(x)] += x * g   # slap echo off the temple
    y *= 0.9 / np.abs(y).max(); wavfile.write(f'{out}/{k}.wav', SR, (y * 32767).astype(np.int16)); print(k, round(len(y) / SR, 2), 's')

# wind loop (6 s, crossfaded) and chime
n = 6 * SR; w = rng.normal(0, 1, n + SR); w = bp(w, 150, 1200) * (0.7 + 0.3 * np.sin(2 * np.pi * 0.23 * np.arange(n + SR) / SR))
f = np.linspace(0, 1, SR); w[:SR] = w[:SR] * f + w[n:n + SR] * (1 - f); w = w[:n]; w *= 0.8 / np.abs(w).max()
wavfile.write(f'{out}/wind_loop.wav', SR, (w * 32767).astype(np.int16))
n = int(1.6 * SR); c = np.zeros(n)
for k, m in enumerate([84, 88, 91, 96, 100]):
    i = int(k * 0.07 * SR); tt = np.arange(n - i) / SR; c[i:] += np.sin(2 * np.pi * note(m) * tt) * np.exp(-tt / 0.5) * 0.3 + np.sin(2 * np.pi * note(m) * 2.76 * tt) * np.exp(-tt / 0.15) * 0.08
c *= 0.8 / np.abs(c).max(); wavfile.write(f'{out}/wand_chime.wav', SR, (c * 32767).astype(np.int16)); print('wind + chime done')
