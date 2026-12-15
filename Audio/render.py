"""Offline sound design for Boyce's Mod. Run with Python 3.12, NumPy and SciPy.

All sources are generated here. No recordings or game files are required.
The compiled mod contains the rendered stereo PCM, not a Python runtime.
"""
from pathlib import Path
import wave

import numpy as np
from scipy import signal

ROOT = Path(__file__).resolve().parent
RATE = 48000
TAU = np.pi * 2
rng = np.random.default_rng(525063)


def clock(seconds):
    return np.arange(round(seconds * RATE)) / RATE


def line(x, *breaks):
    return np.interp(x, breaks[::2], breaks[1::2])


def smooth(t, a, b):
    z = np.clip((t-a)/(b-a), 0, 1)
    return z*z*(3-2*z)


def phase(hz):
    return np.cumsum(hz) * (TAU / RATE)


def band(a, lo, hi, order=2):
    return signal.sosfilt(signal.butter(order, (lo, hi), fs=RATE, btype='bandpass', output='sos'), a)


def unit(a):
    return a / max(1.e-9, np.sqrt(np.mean(a*a)))


def wind(t, lo, hi):
    return unit(band(rng.normal(size=len(t)), lo, hi))


def flutter(t, rate):
    return np.interp(t*rate, np.arange(int(t[-1]*rate)+2), rng.standard_normal(int(t[-1]*rate)+2))


def sweep(t, first, last, q=5, amount=1.0):
    # Smoothly morph between neighbouring narrow bands of filtered air.
    x = np.linspace(0, 1, len(t)) ** amount
    count = max(5, int(abs(np.log2(first/last))*q))
    out = np.zeros_like(t)
    for i, f in enumerate(np.geomspace(first, last, count)):
        weight = np.maximum(0, 1-np.abs(x*(count-1)-i))
        out += np.sqrt(weight) * wind(t, f*(1-.6/q), f*(1+.6/q))
    return out


class Track:
    def __init__(self, seconds):
        self.a = np.zeros((round(seconds*RATE), 2))

    def put(self, start, a, gain=1., pan=0.):
        offset = round(start*RATE)
        n = min(len(a), len(self.a)-offset)
        if n <= 0:
            return
        wavelet = a[:n] * gain
        az = (np.clip(pan, -1, 1) + 1) * (np.pi / 4)
        if np.ndim(az):
            az = az[:n]
        self.a[offset:offset+n, 0] += wavelet * np.cos(az)
        self.a[offset:offset+n, 1] += wavelet * np.sin(az)

    def boom(self, start, seconds, power, pan=0., base=52):
        t = clock(seconds)
        x = t/seconds
        low = np.sin(phase(base * (1 + 2.7*np.exp(-x*29) - .30*x)))
        grit = wind(t, 32, 175) + .50*wind(t, 180, 640) + .16*wind(t, 500, 2350)
        rumble = np.tanh(1.24*low + grit*(.92+.20*flutter(t,34)))
        transient = .88*wind(t, 700, 8500)*np.exp(-x*47)
        a = rumble * np.exp(-3.4*x) + transient
        self.put(start, a*smooth(t,0,.001)*(1-smooth(x,.68,1)), power, pan)

    def streak(self, start, seconds, lo, hi, volume, pan=0, hardness=1.):
        t = clock(seconds)
        u = t/seconds
        hz = lo * (hi/lo)**(u**hardness)
        air = sweep(t, lo, hi, 3.9, hardness)
        ring = np.sin(phase(hz*(1+.012*flutter(t,34))))
        self.put(start, (.48*air+.32*ring)*np.sin(np.pi*u)**.84, volume, pan)

    def bell(self, start, length, freq, level, pan=0.):
        t = clock(length)
        a = np.zeros_like(t)
        for k, ratio in enumerate([1., 1.0026, 2.008, 3.059, 4.119, 5.402]):
            if freq*ratio > 17000:
                break
            a += (np.sin(TAU*freq*ratio*t + .7*np.exp(-t*100)) *
                  [1,.53,.48,.19,.09,.05][k]*np.exp(-t*(3.7+1.5*k)/length))
        self.put(start, a*smooth(t,0,.003)*(1-smooth(t,.80*length,length)), level, pan)

    def roar(self, start, length, gain, pitch=1.):
        # Uneven paired vocal folds. A subharmonic rasp drives an opening
        # throat resonance, followed by a higher, tearing metallic cry.
        t = clock(length)
        x = t/length
        env = line(x,0,0,.026,.43,.087,.96,.16,.7,.205,.83,.33,1,.55,.87,.72,.7,.89,.16,1,0)
        f = pitch*line(x,0,69,.05,117,.125,167,.184,111,.255,206,.375,251,
                       .59,219,.71,187,.875,116,1,70)
        vibrato = .067*np.sin(phase(18+16*x)) + .041*flutter(t,53) + .033*flutter(t,255)
        f *= (1+vibrato)
        ph = phase(f)
        low = np.sin(phase(f*.488)) + .46*np.sin(phase(f*.244))
        fold = signal.sawtooth(ph,.12) + .74*signal.sawtooth(phase(f*.514),.23)
        air = wind(t,170,8200)
        pulse = np.maximum(.18,np.sin(ph*.496)+.48)
        source = np.tanh(1.29*fold+.55*low+.42*air*pulse)
        formant = unit(band(source,295,720))*.81 + unit(band(source,860,1310))*.62
        bright = unit(band(source,1610,2380))*.46 + unit(band(source,2830,4720))*.24
        g = line(x,0,510,.13,720,.2,621,.33,1420,.52,1380,.66,1010,.93,424,1,277)
        shriek = np.sin(phase(g*pitch*(1+vibrato*.59))+.87*np.sin(ph*.5))
        bright += .69*shriek + .29*sweep(t,3000,810,3.0)
        opening = smooth(x,.10,.29)
        # A second, much larger larynx and a lung full of turbulent air
        # carry the low roar past the short metallic part of the cry.
        bass = phase(f*.38*(1+.049*flutter(t,32)))
        growl = np.tanh(1.74*np.sin(bass)+.74*np.sin(2.1*bass)+.84*wind(t,61,413))
        breath = unit(band(air*(1+.55*np.sin(bass)),260,1140))
        chest = (1.10*growl + .54*breath + .17*wind(t,80,590))*smooth(x,0,.144)
        release = line(x,0,.4,.21,.84,.58,1,.72,.92,.88,.54,1,0)
        self.put(start+.013, chest*release, .43*gain,-.08)
        a = .8*low + .53*source + formant + (.34+opening)*bright
        a = np.tanh(a*.82) + .2*bright*opening
        self.put(start, a*env*(.85+.12*flutter(t,80)),gain)
        self.put(start, wind(t,740,3400)*env*pulse,gain*.11,-.18)
        self.put(start+.012,wind(t,2800,7100)*env*pulse,gain*.056,.32)

    def save(self, name, target, decay=.48, space=.19):
        # Early stereo reflections, then a short airy, diffuse tail. Keep
        # sub-bass centred so the impact survives mono playback.
        n = len(self.a)
        t = clock(n/RATE)
        dry = self.a.mean(axis=1)
        for k in range(2):
            irt = clock(decay)
            ir = band(rng.normal(size=len(irt)), 175, 5500) * np.exp(-irt*5.5/decay)
            ir *= smooth(irt,.018,.044)
            ir /= np.sqrt((ir*ir).sum())
            for delay, level in [(.027+k*.009,.58),(.072-k*.016,.35),(.121+k*.015,.22)]:
                ir[round(delay*RATE)] += level
            wet = signal.fftconvolve(dry, ir)[:n]
            self.a[:,k] = band(self.a[:,k]+space*wet, 28, 15700)
        self.a *= (1-smooth(t[:,None],t[-1]-.064,t[-1]))
        self.a = np.tanh(self.a * (.73 if name == "Blast" else 1.05))
        self.a *= target / max(np.abs(self.a).max(),.001)
        samples = np.round(self.a * 32767).astype('<i2')
        with wave.open(str(ROOT/(name+'.wav')), 'wb') as f:
            f.setparams((2,2,RATE,n,'NONE','not compressed'))
            f.writeframes(samples.tobytes())
        print(f'{name}: {len(samples)/RATE:.3f}s, {20*np.log10(np.sqrt((self.a**2).mean())):.1f} dB RMS')



def ascent():
    s = Track(4.25)
    # The intake draws in from both sides and collapses to centre on launch.
    t = clock(.54)
    for side in [-1, 1]:
        s.put(0, sweep(t,290,1910,3.4)*smooth(t,0,.51)*(1-smooth(t,.50,.54)),
              .27,side*(1-t/.54))
    s.streak(.02,.50,63,302,.46,0,1.84)
    s.boom(.52,.71,1.25,base=69)
    s.streak(.515,.38,4220,385,.69,-.28,.46)
    s.streak(.53,.43,2400,160,.48,.21,.50)
    t = clock(1.51)
    for pan in [-.79,.79]:
        a = (.42*wind(t,110,610)+.22*wind(t,740,4520)+.32*sweep(t,235,1450,3))
        s.put(.52,a*(1+.10*flutter(t,27))*smooth(t,0,.15)*(1-smooth(t,.42,1.51)),.67,pan)
    s.streak(.63,1.30,406,2070,.19,0,.8)
    s.streak(1.42,.57,730,4150,.13,.25,1.75)
    s.bell(1.975,.57,1810,.20,-.14)
    s.bell(2.025,.47,2713,.11,.37)
    s.bell(2.059,.35,3614,.082,.01)
    # Cut from the distant star to the open jaw. Leave room between
    # the end of the cry and the accelerating pressure front.
    s.streak(2.37,.29,1040,128,.46)
    s.boom(2.484,.75,.68,base=60)
    s.roar(2.51,.95,1.04)
    s.streak(3.24,.31,287,1820,.29)
    s.boom(3.48,.44,.73,base=66)
    t = clock(.77)
    pan = -.77 + 1.68*smooth(t,.486,.644)
    amp = (.11+.86*smooth(t,0,.588))*(1-smooth(t,.578,.709))
    hz = line(t,0,480,.32,810,.51,1560,.565,1590,.593,720,.656,189,.77,96)
    air = .65*wind(t,100,550)+.38*wind(t,740,5360)+.22*np.sin(phase(hz*(1+.015*flutter(t,48))))
    s.put(3.42,amp*air,1.,pan)
    s.streak(3.75,.32,620,3520,.48,-.5,1.4)
    s.streak(3.963,.178,4230,141,1.01,.41,.54)
    s.boom(4.0,.129,.81,.32,103)
    s.save("Ascent", .78, .56,.21)

    # Separate impact cue. A wall can interrupt the dive before crossing.
    s = Track(1.40)
    s.boom(0,1.32,1.43,0,56)
    s.boom(.026,.60,1.08,-.53,80)
    s.boom(.069,1.25,.78,.56,48)
    s.streak(0,.248,2620,106,.71,.18,.38)
    t = clock(1.40)
    for side in [-.87,.87]:
        debris = (.71*wind(t,45,330)+.35*wind(t,390,2400)+.14*wind(t,2500,7300))
        s.put(0,debris*(1+.19*flutter(t,26))*smooth(t,0,.018)*np.exp(-2.7*t),.77,side)
        s.streak(.083,.82,660,92,.52,side,.48)
    for start in [.149,.21,.33,.49,.62,.83]:
        s.boom(start,.38,.48*(1-start),rng.uniform(-.91,.91),rng.uniform(51,119))
    # The shock front rolls out, reflecting once off the terrain.
    s.boom(.19,.95,.77,.03,45)
    s.boom(.415,.77,.39,-.34,62)
    s.put(0,wind(t,53,167)*smooth(t,.03,.15)*np.exp(-t*2.8),.65)
    s.save("Blast",.90,.92,.26)


def meteor():
    s = Track(1.40)
    # Short enough to retrigger on primary fire. One shower per cast,
    # independent of the number of targets in the level.
    s.streak(0,.218,340,3170,.74,0,1.7)
    s.roar(.01,.39,.45,1.48)
    s.boom(.18,.46,.92,base=105)
    s.streak(.179,.32,4070,330,.52,-.23,.39)
    s.streak(.20,.46,2280,224,.29,.23,.48)
    s.streak(.22,.53,381,2240,.47,.12,1.24)
    s.boom(.707,.37,.71,base=132)
    for i, pan in enumerate([-.67,.60,-.28,.31,0.]):
        s.streak(.68+i*.055,.44-i*.021,2600-i*152,239-i*11,.37,pan,1.5)
        s.boom(1.11+i*.041,.27-i*.015,1.-i*.12,pan*.85,68+i*15)
    t = clock(.56)
    s.put(.18,wind(t,470,5200)*smooth(t,0,.022)*np.exp(-6*t),.24)
    s.put(.71,wind(t,226,1700)*np.sin(t/.56*np.pi),.21)
    s.save("Meteor",.53,.32,.18)


def evolution():
    s = Track(4.5)
    # Air and glass twist around the centre, then freeze just before reveal.
    for i,f in enumerate([872,1309,1745,2617]):
        s.bell(.035+i*.067,1.17,f,.255/(1+.34*i),(-1)**i*.38)
    t = clock(2.56)
    env = smooth(t,.015,.53)*(.35+.65*smooth(t,.55,2.44))*(1-smooth(t,2.40,2.56))
    ph = phase(48+86*(t/2.56)**2)
    s.put(.01, (.5*np.sin(ph)+.23*np.sin(ph*2.004)+.2*wind(t,90,230))*env,.81)
    for side in [-1,1]:
        az = side*.86*np.cos(phase(.38+.75*t))
        airy = .33*sweep(t,255,2340,3.5,1.44)+.105*wind(t,1300,8200)
        s.put(.02,airy*env,.84,az)
        s.streak(.28,.91,270,1610,.20,side*.49)
        s.streak(1.19,1.26,425,3220,.31,-side*.55,1.65)
    for i in range(14):
        s.bell(.62+.115*i,.55,rng.choice([872,1308,1744,2180,2616])*(1+rng.normal()*.004),
               .069,rng.uniform(-.82,.82))
    for i,start in enumerate([2.24,2.29,2.37,2.416]):
        pan = (-1)**i*.57
        s.boom(start,.15,.40,pan,186)
        s.bell(start,.24,2480+i*431,.12,pan)
    s.streak(2.398,.256,350,3880,.54)
    s.boom(2.65,1.34,1.24,base=64)
    s.streak(2.64,.56,1780,144,.58,0,.44)
    s.roar(2.71,.77,.62,.88)
    for i in range(20):
        angle = rng.uniform(-.89,.89)
        s.bell(2.65+rng.uniform(0,.28),rng.uniform(.28,.65),
               rng.uniform(1700,4420),rng.uniform(.034,.094),angle)
    # Emblem rises past the horns.
    s.streak(3.29,.92,470,2190,.25)
    for i, f in enumerate([654,981,1308,1648,1962,2616]):
        s.bell(3.353+.072*i,.98-.05*i,f,.237-i*.018,(-1)**i*.28)
    s.save("Evolution",.72,.67,.26)


if __name__ == '__main__':
    ascent()
    meteor()
    evolution()
