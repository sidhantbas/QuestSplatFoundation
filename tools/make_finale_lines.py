# Story lines for the finale (score, beat drop) (macOS `say -v Daniel`, same PA treatment as make_journey_audio.py).
#   python3 tools/make_finale_lines.py Assets/Audio/Journey
import sys, os, subprocess, tempfile, numpy as np
from scipy.signal import butter, sosfilt
from scipy.io import wavfile
out = sys.argv[1]; SR = 44100
def bp(x, a, b, o=2): return sosfilt(butter(o, [a, b], 'band', fs=SR, output='sos'), x)
lines = {'dj_score_all': "Welcome to the temple of music! Five out of five, you lit up the whole town! Now come to the front of the stage, and drop the beat!",
         'dj_score_some': "Welcome to the temple of music! Now let's wake up the whole town. Come to the front of the stage, and drop the beat!",
         'dj_prompt': "Hit the glowing button!",
         'dj_drop': "Three! Two! One! Make some noise!"}
tmp = tempfile.mkdtemp(dir=os.environ.get('TMPD', None))
for k, s in lines.items():
    a = f'{tmp}/{k}.aiff'; w = f'{tmp}/{k}.wav'
    subprocess.run(['say', '-v', 'Daniel', '-r', '185', '-o', a, s], check=True)
    subprocess.run(['afconvert', '-f', 'WAVE', '-d', 'LEI16@44100', '-c', '1', a, w], check=True)
    sr, x = wavfile.read(w); x = x.astype(np.float32) / 32768
    x = bp(x, 180, 6500); x = np.tanh(x * 2.2) / np.tanh(2.2)
    y = np.zeros(len(x) + int(0.9 * SR)); y[:len(x)] += x
    for d, g in ((0.11, 0.35), (0.24, 0.2), (0.40, 0.1)): i = int(d * SR); y[i:i + len(x)] += x * g
    y *= 0.9 / np.abs(y).max(); wavfile.write(f'{out}/{k}.wav', SR, (y * 32767).astype(np.int16)); print(k, round(len(y) / SR, 2), 's')
