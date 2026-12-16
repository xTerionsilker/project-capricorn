#!/usr/bin/env python3
"""Генератор звуков Project Capricorn — «звуковая ДНК Капри».

Пересоздаёт все .wav в ProjectCapricorn/Assets/Sounds/ с нуля.
Запуск:  pip install numpy && python tools/generate_capri_sounds.py

Дизайн: у каждого эффекта 3-5 вариантов, отличающихся контуром/ритмом/
тембром (не транспозицией одного патча). Общие черты Капри во всех
семействах: голосоподобные chirp-подъёмы с вибрато (игривoе «~»),
глитч-статтеры, трескучая молния (crackle + zap-свип), wink-chirp
в конце успешных звуков и «приземления» молнии.
Формат вывода: mono, 44100 Hz, 16-bit PCM, пик ~0.88 (как раньше;
SoundService дополнительно нормализует RMS при загрузке).
"""

import os
import wave

import numpy as np

SR = 44100
PEAK = 0.88
OUT_DIR = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..",
                       "ProjectCapricorn", "Assets", "Sounds")

HARMONICS_BRIGHT = [1.0, 0.45, 0.18, 0.07]   # мягкая пила (основной тембр)
HARMONICS_SOFT = [1.0, 0.30, 0.10, 0.04]     # более круглый тон
HARMONICS_VOICE = [0.7, 1.0, 0.6, 0.25]      # голосоподобный блип (форманта)
HARMONICS_BUZZ = [1.0, 0.0, 0.4, 0.0, 0.15]  # мягкий квадрат для ошибки


def _time(dur):
    return np.arange(int(dur * SR)) / SR


def _env(dur, attack=0.003, tau=None, end_level=0.0):
    t = _time(dur)
    a = np.minimum(1.0, t / max(attack, 1e-4))
    a = 0.5 - 0.5 * np.cos(np.pi * a)
    if tau is None:
        tau = dur / 3.0
    decay = end_level + (1.0 - end_level) * np.exp(-t / tau)
    return a * decay


def _tone(dur, freq, harmonics=HARMONICS_BRIGHT, vib_rate=0.0, vib_depth=0.0,
          vib_delay=0.0, tau=None, attack=0.003):
    """Тон с траекторией частоты (scalar или массив на каждый сэмпл)."""
    t = _time(dur)
    f = np.full(len(t), float(freq)) if np.isscalar(freq) else np.asarray(freq, dtype=float)
    if vib_rate > 0 and vib_depth > 0:
        ramp = np.clip((t - vib_delay) / max(dur - vib_delay, 0.01), 0.0, 1.0)
        f = f * (1.0 + vib_depth * ramp * np.sin(2 * np.pi * vib_rate * t))
    phase = 2 * np.pi * np.cumsum(f) / SR
    sig = np.zeros(len(t))
    for k, amp in enumerate(harmonics, start=1):
        if amp:
            sig += amp * np.sin(k * phase)
    return sig * _env(dur, attack=attack, tau=tau)


def _sweep_freq(dur, f0, f1, curve="exp"):
    u = _time(dur) / dur
    if curve == "exp":
        return f0 * (f1 / f0) ** u
    if curve == "scoop":  # плавный подъём/спад с ease-in-out
        s = 0.5 - 0.5 * np.cos(np.pi * u)
        return f0 + (f1 - f0) * s
    return f0 + (f1 - f0) * u


def _chirp(dur, f0, f1, curve="scoop", harmonics=HARMONICS_BRIGHT, **kw):
    return _tone(dur, _sweep_freq(dur, f0, f1, curve), harmonics=harmonics, **kw)


def _noise(dur, seed):
    rng = np.random.default_rng(seed)
    return rng.standard_normal(int(dur * SR))


def _lowpass(x, coeff):
    y = np.empty_like(x)
    acc = 0.0
    for i, v in enumerate(x):
        acc += coeff * (v - acc)
        y[i] = acc
    return y


def _highpass(x, coeff):
    y = np.empty_like(x)
    acc = 0.0
    for i, v in enumerate(x):
        acc += coeff * (v - acc)
        y[i] = v - acc
    return y


def _peak_norm(x, target=1.0):
    peak = np.abs(x).max() if len(x) else 0.0
    return x * (target / peak) if peak > 1e-9 else x


def _spark(dur, seed, tau=None, bright=True):
    """Короткий искровой/щелчковый всплеск шума."""
    n = _noise(dur, seed)
    n = _highpass(n, 0.15) if bright else _lowpass(n, 0.25)
    n = _peak_norm(n, 1.0)
    return n * _env(dur, attack=0.0005, tau=tau if tau else dur / 4.0)


def _crackle(dur, seed, bursts):
    """Треск молнии: шум с AM-гейтом из случайных всплесков.

    bursts: список (центр_сек, амплитуда, ширина_сек).
    """
    rng = np.random.default_rng(seed + 777)
    n = _noise(dur, seed)
    n = _lowpass(n, 0.35) * 0.7 + _highpass(n, 0.08) * 0.5
    t = _time(dur)
    gate = np.full(len(t), 0.06)
    for center, amp, width in bursts:
        gate += amp * np.exp(-((t - center) ** 2) / (2 * width ** 2))
    # редкие одиночные импульсы-трески поверх
    clicks = np.zeros(len(t))
    for _ in range(int(dur * 40)):
        idx = rng.integers(0, len(t))
        clicks[idx] += rng.uniform(0.5, 1.4) * rng.choice([-1, 1])
    clicks = _lowpass(clicks, 0.5)
    return _peak_norm(n * np.minimum(gate, 1.2) + clicks * 0.35, 1.0)


def _bitcrush(x, bits):
    levels = 2 ** bits
    return np.round(np.clip(x, -1, 1) * levels) / levels


def _decimate_hold(x, factor):
    idx = (np.arange(len(x)) // factor) * factor
    return x[np.minimum(idx, len(x) - 1)]


def _gate(x, pattern):
    """pattern: список (вкл/выкл) равных сегментов."""
    seg = len(x) // len(pattern)
    out = x.copy()
    for i, on in enumerate(pattern):
        if not on:
            out[i * seg:(i + 1) * seg] = 0.0
    return out


def _buf(dur):
    return np.zeros(int(dur * SR))


def _place(buf, sig, offset_sec, gain=1.0):
    start = int(offset_sec * SR)
    end = min(len(buf), start + len(sig))
    if start < len(buf) and end > start:
        buf[start:end] += gain * sig[:end - start]
    return buf


def _wink(buf, offset, f0=900.0, f1=1350.0, gain=0.4):
    """Фирменный подмигивающий chirp Капри в конце звука."""
    _place(buf, _chirp(0.07, f0, f1, harmonics=HARMONICS_VOICE, tau=0.03), offset, gain)


def _sparkle(buf, seed, start, end, count=3, gain=0.18):
    rng = np.random.default_rng(seed)
    for _ in range(count):
        off = rng.uniform(start, end)
        f = rng.uniform(2300, 3400)
        _place(buf, _tone(rng.uniform(0.015, 0.03), f, harmonics=HARMONICS_SOFT, tau=0.008), off, gain)


def _finish(x):
    x = np.asarray(x, dtype=float)
    if len(x) == 0:
        return x
    # мягкие края против щелчков (1 мс)
    n = min(int(0.001 * SR), len(x) // 2)
    if n > 0:
        ramp = 0.5 - 0.5 * np.cos(np.linspace(0, np.pi, n))
        x[:n] *= ramp
        x[-n:] *= ramp[::-1]
    peak = np.abs(x).max()
    if peak > 1e-6:
        x = x * (PEAK / peak)
    return x


def _write(name, x):
    x = _finish(x)
    path = os.path.join(OUT_DIR, name)
    int16 = np.clip(np.round(x * 32767), -32768, 32767).astype(np.int16)
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(int16.tobytes())
    rms = float(np.sqrt((x ** 2).mean())) if len(x) else 0.0
    print(f"{name:34} dur={len(x)/SR:.3f}s peak={np.abs(x).max():.2f} rms={rms:.3f}")
    return x


# ---------------------------------------------------------------- WakePing
def wake_ping(v):
    dur = 0.38
    b = _buf(dur)
    ping = lambda f, d=0.16: _tone(d, f, harmonics=HARMONICS_BRIGHT, tau=0.07, attack=0.002)
    if v == 1:  # классический двойной пинг-призыв
        _place(b, ping(880), 0.0, 0.9)
        _place(b, _tone(0.20, 1174, harmonics=HARMONICS_BRIGHT, tau=0.09,
                        vib_rate=22, vib_depth=0.006, vib_delay=0.08), 0.11, 1.0)
        _sparkle(b, 11, 0.20, 0.32, count=2, gain=0.12)
    elif v == 2:  # chirp вверх + собственническое эхо
        _place(b, _chirp(0.13, 700, 1180, harmonics=HARMONICS_BRIGHT, tau=0.06), 0.0, 1.0)
        _place(b, ping(1180, 0.12), 0.16, 0.45)
    elif v == 3:  # взволнованная трель «эй-эй-эй»
        for i, f in enumerate([987, 1174, 987, 1318]):
            _place(b, ping(f, 0.07), i * 0.06, 0.85 if i < 3 else 1.0)
        _place(b, _tone(0.12, 1318, harmonics=HARMONICS_SOFT, tau=0.06), 0.24, 0.9)
    elif v == 4:  # один пинг с широким вибрато и хихикающим подъёмом хвоста
        _place(b, _tone(0.22, 1046, harmonics=HARMONICS_BRIGHT, tau=0.10,
                        vib_rate=27, vib_depth=0.014, vib_delay=0.05), 0.0, 1.0)
        _place(b, _chirp(0.08, 1180, 1560, harmonics=HARMONICS_VOICE, tau=0.035), 0.20, 0.5)
    else:  # восходящая лесенка из трёх пингов
        for i, f in enumerate([784, 988, 1174]):
            _place(b, ping(f, 0.10), i * 0.09, 0.85 + i * 0.08)
        _sparkle(b, 15, 0.27, 0.34, count=2, gain=0.14)
    return b


# -------------------------------------------------------------- BubbleBlip
def bubble_blip(v):
    dur = 0.14
    b = _buf(dur)
    voice = lambda sig, g=1.0, off=0.0: _place(b, sig, off, g)
    breath = _lowpass(_noise(dur, 100 + v), 0.08) * _env(dur, tau=0.05) * 0.05
    b += breath
    if v == 1:  # «pop!» вверх
        voice(_chirp(0.09, 420, 640, harmonics=HARMONICS_VOICE, tau=0.04))
    elif v == 2:  # утверждение вниз
        voice(_chirp(0.09, 640, 430, harmonics=HARMONICS_VOICE, tau=0.04))
    elif v == 3:  # слог вверх-вниз
        voice(_chirp(0.05, 480, 720, harmonics=HARMONICS_VOICE, tau=0.025))
        voice(_chirp(0.06, 720, 540, harmonics=HARMONICS_VOICE, tau=0.03), off=0.045)
    elif v == 4:  # двойной «ти-ти»
        voice(_chirp(0.045, 500, 760, harmonics=HARMONICS_VOICE, tau=0.02))
        voice(_chirp(0.055, 760, 920, harmonics=HARMONICS_VOICE, tau=0.025), off=0.05)
    else:  # ворчливо-щёбечущий с вибрато
        voice(_tone(0.11, _sweep_freq(0.11, 560, 500, "lin") *
                    (1 + 0.10 * np.sin(2 * np.pi * 24 * _time(0.11)) *
                     np.clip(_time(0.11) / 0.03, 0, 1)),
                    harmonics=HARMONICS_VOICE, tau=0.05))
    return b


# ----------------------------------------------------------------- UiClick
def ui_click(v):
    dur = 0.07
    b = _buf(dur)
    _place(b, _spark(0.03, 200 + v, tau=0.008), 0.0, 0.35 if v == 4 else 0.5)
    if v == 1:  # снап вниз
        _place(b, _chirp(0.035, 1800, 1200, curve="lin", harmonics=HARMONICS_SOFT, tau=0.012), 0.0, 0.8)
    elif v == 2:  # флик вверх
        _place(b, _chirp(0.035, 1400, 1950, harmonics=HARMONICS_SOFT, tau=0.012), 0.0, 0.8)
    elif v == 3:  # двойной тик
        _place(b, _tone(0.025, 1700, harmonics=HARMONICS_SOFT, tau=0.008), 0.0, 0.7)
        _place(b, _tone(0.025, 2050, harmonics=HARMONICS_SOFT, tau=0.008), 0.028, 0.9)
    elif v == 4:  # почти чистый искровой щелчок, но тон держит характер
        _place(b, _tone(0.03, 2350, harmonics=HARMONICS_SOFT, tau=0.010), 0.0, 0.8)
        _place(b, _spark(0.045, 204, tau=0.014, bright=False), 0.0, 0.35)
    else:  # chirp вниз с микроб-вибрато
        _place(b, _chirp(0.05, 2050, 950, harmonics=HARMONICS_SOFT, tau=0.018,
                         vib_rate=30, vib_depth=0.02, vib_delay=0.015), 0.0, 0.8)
    return b


# ------------------------------------------------------------------ UiTick
def ui_tick(v):
    dur = 0.045
    b = _buf(dur)
    if v == 1:  # высокий пинг
        _place(b, _tone(0.035, 2450, harmonics=HARMONICS_SOFT, tau=0.010), 0.0, 0.8)
    elif v == 2:  # чистая, но не шипящая искра
        _place(b, _spark(0.018, 302, tau=0.005, bright=False), 0.0, 0.85)
        _place(b, _tone(0.02, 2600, harmonics=HARMONICS_SOFT, tau=0.006), 0.0, 0.35)
    elif v == 3:  # микрофлик вверх
        _place(b, _chirp(0.025, 1850, 2650, harmonics=HARMONICS_SOFT, tau=0.008), 0.0, 0.8)
    else:  # микрофлик вниз
        _place(b, _chirp(0.025, 2650, 1800, harmonics=HARMONICS_SOFT, tau=0.008), 0.0, 0.8)
    return b


# --------------------------------------------------------------- TabSwitch
def tab_switch(v):
    dur = 0.11
    b = _buf(dur)
    tick = lambda off, g=0.5: _place(b, _spark(0.02, 400 + v, tau=0.006), off, g)
    if v == 1:  # зип вверх + тик
        _place(b, _chirp(0.07, 600, 1450, curve="exp", harmonics=HARMONICS_SOFT, tau=0.03), 0.0, 0.9)
        tick(0.065, 0.35)
    elif v == 2:  # зип вниз (назад) + тик
        _place(b, _chirp(0.07, 1600, 700, curve="exp", harmonics=HARMONICS_SOFT, tau=0.03), 0.0, 0.9)
        tick(0.065, 0.35)
    elif v == 3:  # лесенка из двух ступеней
        _place(b, _tone(0.035, 720, harmonics=HARMONICS_BRIGHT, tau=0.015), 0.0, 0.8)
        _place(b, _tone(0.035, 1080, harmonics=HARMONICS_BRIGHT, tau=0.015), 0.035, 0.85)
        _place(b, _tone(0.04, 1500, harmonics=HARMONICS_BRIGHT, tau=0.018), 0.07, 0.95)
    else:  # флик с глитч-запинкой посередине
        s = _chirp(0.08, 650, 1550, curve="exp", harmonics=HARMONICS_BRIGHT, tau=0.035)
        _place(b, _gate(s, [True, True, False, True, True]), 0.0, 0.9)
        tick(0.075, 0.4)
    return b


# ------------------------------------------------------------------ UiOpen
def ui_open(v):
    dur = 0.20
    b = _buf(dur)
    if v == 1:  # поднимающийся chirp с вибрато
        _place(b, _chirp(0.15, 500, 980, harmonics=HARMONICS_BRIGHT, tau=0.07,
                         vib_rate=20, vib_depth=0.008, vib_delay=0.07), 0.0, 0.95)
    elif v == 2:  # «иди сюда~» двойной подъём
        _place(b, _chirp(0.08, 600, 900, harmonics=HARMONICS_BRIGHT, tau=0.035), 0.0, 0.85)
        _place(b, _chirp(0.10, 900, 1250, harmonics=HARMONICS_BRIGHT, tau=0.045), 0.07, 1.0)
    elif v == 3:  # свип вверх + глитч-искры в конце
        _place(b, _chirp(0.13, 480, 1100, curve="exp", harmonics=HARMONICS_BRIGHT, tau=0.06), 0.0, 0.95)
        _sparkle(b, 33, 0.11, 0.17, count=3, gain=0.22)
    else:  # мини-арпеджио с wink-подъёмом
        for i, f in enumerate([523, 784, 1046]):
            _place(b, _tone(0.07, f, harmonics=HARMONICS_SOFT, tau=0.035), i * 0.045, 0.8)
        _wink(b, 0.13, 1150, 1500, gain=0.35)
    return b


# ----------------------------------------------------------------- UiClose
def ui_close(v):
    dur = 0.20
    b = _buf(dur)
    if v == 1:  # спокойный спад
        _place(b, _chirp(0.15, 980, 500, harmonics=HARMONICS_BRIGHT, tau=0.07,
                         vib_rate=18, vib_depth=0.006, vib_delay=0.07), 0.0, 0.9)
    elif v == 2:  # спад + протестующий писк «уже ухожу?»
        _place(b, _chirp(0.12, 950, 480, harmonics=HARMONICS_BRIGHT, tau=0.055), 0.0, 0.9)
        _place(b, _chirp(0.06, 520, 760, harmonics=HARMONICS_VOICE, tau=0.025), 0.12, 0.55)
    elif v == 3:  # снап-закрытие + щелчок
        _place(b, _chirp(0.09, 1250, 380, curve="exp", harmonics=HARMONICS_BRIGHT, tau=0.04), 0.0, 1.0)
        _place(b, _spark(0.025, 503, tau=0.007), 0.085, 0.6)
    else:  # нисходящая лесенка
        for i, f in enumerate([1046, 784, 587]):
            _place(b, _tone(0.07, f, harmonics=HARMONICS_SOFT, tau=0.035), i * 0.05, 0.85)
    return b


# ------------------------------------------------------------------- CmdOk
def cmd_ok(v):
    dur = 0.42
    b = _buf(dur)
    note = lambda f, d=0.09, g=0.9, off=0.0, **kw: _place(b, _tone(d, f, harmonics=HARMONICS_BRIGHT, tau=0.045, **kw), off, g)
    if v == 1:  # арпеджио + wink-хвост с вибрато
        note(659, off=0.0)
        note(880, off=0.07)
        note(1318, d=0.14, off=0.14, vib_rate=24, vib_depth=0.008, vib_delay=0.06)
        _wink(b, 0.26, 1350, 1750, gain=0.3)
    elif v == 2:  # четыре ноты + хихикающая трель
        for i, f in enumerate([523, 659, 784, 1046]):
            note(f, d=0.07, off=i * 0.055, g=0.85)
        for i in range(3):
            note(1046 if i % 2 == 0 else 880, d=0.045, off=0.23 + i * 0.04, g=0.7)
    elif v == 3:  # двойной прыжок вверх, второй выше
        _place(b, _chirp(0.10, 700, 1100, harmonics=HARMONICS_BRIGHT, tau=0.045), 0.0, 0.95)
        _place(b, _chirp(0.13, 800, 1280, harmonics=HARMONICS_BRIGHT, tau=0.06,
                         vib_rate=22, vib_depth=0.007, vib_delay=0.07), 0.11, 1.0)
    else:  # большой скачок + глитч-искры + подъём
        note(880, d=0.08, off=0.0)
        note(1174, d=0.12, off=0.08)
        _sparkle(b, 44, 0.09, 0.20, count=3, gain=0.2)
        _place(b, _chirp(0.09, 1250, 1650, harmonics=HARMONICS_VOICE, tau=0.04), 0.19, 0.55)
    return b


# ---------------------------------------------------------------- CmdError
def cmd_error(v):
    dur = 0.34
    b = _buf(dur)
    if v == 1:  # насмешливый wah вниз, два импульса «не-а, не-а»
        for off in (0.0, 0.15):
            _place(b, _chirp(0.13, 720, 300, harmonics=HARMONICS_BUZZ,
                             tau=0.06, vib_rate=16, vib_depth=0.03, vib_delay=0.04), off, 0.9)
    elif v == 2:  # глитч-статтер вниз: кусочки с провалами
        s = _chirp(0.24, 880, 430, harmonics=HARMONICS_BUZZ, tau=0.11,
                   vib_rate=14, vib_depth=0.02, vib_delay=0.1)
        _place(b, _gate(s, [True, False, True, True, False, True]), 0.0, 0.95)
    elif v == 3:  # саггинг-базз с «цоканьем» искрой сверху
        _place(b, _chirp(0.22, 260, 185, harmonics=HARMONICS_BUZZ, tau=0.10,
                         vib_rate=9, vib_depth=0.06, vib_delay=0.08), 0.0, 0.85)
        _place(b, _spark(0.03, 603, tau=0.01), 0.01, 0.30)
        _place(b, _spark(0.03, 604, tau=0.01), 0.13, 0.25)
    else:  # лесенка вниз + разочарованный писк
        for i, f in enumerate([990, 660, 415]):
            _place(b, _tone(0.09, f, harmonics=HARMONICS_BUZZ, tau=0.045), i * 0.09, 0.9)
        _place(b, _chirp(0.07, 500, 320, harmonics=HARMONICS_VOICE, tau=0.03), 0.25, 0.5)
    return b


# -------------------------------------------------------------- GlitchBurst
def glitch_burst(v):
    rng = np.random.default_rng(700 + v)
    dur = 0.16 + v * 0.015
    b = _buf(dur)
    noise = _peak_norm(_lowpass(_noise(dur, 710 + v), 0.4) * 0.8 + _highpass(_noise(dur, 720 + v), 0.1) * 0.5, 0.9)
    n = len(noise)
    env = _env(dur, attack=0.001, tau=dur * 0.55)
    pat = {
        1: [True, False, True, True, False, True, False, True],
        2: [True, True, False, True, False, False, True, True],
        3: [True, False, False, True, True, False, True, False],
        4: [True, False, True, False, True, False, True, True],
    }[v]
    seg = n // len(pat)
    gated = noise.copy()
    for i, on in enumerate(pat):
        if not on:
            gated[i * seg:(i + 1) * seg] = 0.0
    b += _bitcrush(gated * env, bits=3 + (v % 2)) * 0.8
    b += _decimate_hold(gated * env, 5 + v) * 0.3
    # тональные осколки: тренд питча зависит от варианта
    base = [523, 659, 784, 880, 1046, 1174, 1318]
    for i in range(6):
        if v == 1:
            f = base[i]
        elif v == 2:
            f = base[-(i + 1)]
        elif v == 3:
            f = base[rng.integers(0, len(base))]
        else:
            f = base[i % 3] * 2 if i % 2 else base[i % 3]
        off = rng.uniform(0.01, dur - 0.045)
        _place(b, _tone(rng.uniform(0.015, 0.035), f, harmonics=HARMONICS_BUZZ, tau=0.012), off, 0.5)
    _place(b, _spark(0.02, 730 + v, tau=0.006), 0.0, 0.7)
    return b


# ---------------------------------------------------------- ArriveLightning
def _zap(dur, f0, f1, tau):
    return _tone(dur, _sweep_freq(dur, f0, f1, "exp"),
                 harmonics=[1.0, 0.35, 0.10], tau=tau, attack=0.001)


def arrive_lightning(v):
    dur = 0.46
    b = _buf(dur)
    sub = _tone(dur, _sweep_freq(dur, 130, 42, "exp"), harmonics=[1.0, 0.2], tau=0.16, attack=0.001)
    _place(b, sub, 0.0, 0.35)
    if v == 1:  # классика: один удар + zap-хлыст + приземление
        _place(b, _crackle(dur, 801, [(0.02, 1.2, 0.012), (0.06, 0.9, 0.02), (0.13, 0.55, 0.03), (0.24, 0.3, 0.05)]), 0.0, 0.9)
        _place(b, _zap(0.16, 2600, 320, tau=0.06), 0.0, 0.7)
        _wink(b, 0.34, 950, 1400, gain=0.45)
    elif v == 2:  # двойной удар
        _place(b, _crackle(dur, 802, [(0.02, 1.2, 0.012), (0.09, 0.6, 0.02), (0.20, 1.0, 0.014), (0.30, 0.45, 0.04)]), 0.0, 0.9)
        _place(b, _zap(0.13, 2400, 420, tau=0.05), 0.0, 0.65)
        _place(b, _zap(0.13, 2800, 500, tau=0.05), 0.18, 0.6)
        _wink(b, 0.36, 1050, 1450, gain=0.4)
    elif v == 3:  # зарядка свистом, потом разряд
        _place(b, _chirp(0.14, 500, 2300, curve="exp", harmonics=HARMONICS_BRIGHT, tau=0.07, attack=0.005), 0.0, 0.55)
        _place(b, _crackle(dur - 0.13, 803, [(0.01, 1.3, 0.010), (0.05, 0.8, 0.02), (0.12, 0.4, 0.04)]), 0.13, 0.95)
        _place(b, _zap(0.15, 2700, 300, tau=0.055), 0.13, 0.7)
        _wink(b, 0.36, 900, 1320, gain=0.45)
    else:  # удар + длинный искровый хвост + трельное приземление
        _place(b, _crackle(dur, 804, [(0.02, 1.25, 0.011), (0.07, 0.7, 0.018), (0.16, 0.5, 0.03), (0.28, 0.3, 0.06)]), 0.0, 0.9)
        _place(b, _zap(0.18, 2500, 280, tau=0.07), 0.0, 0.65)
        _sparkle(b, 84, 0.15, 0.32, count=4, gain=0.16)
        for i, f in enumerate([1180, 1320]):
            _place(b, _tone(0.045, f, harmonics=HARMONICS_VOICE, tau=0.02), 0.35 + i * 0.045, 0.4)
    return b


# ---------------------------------------------------------- DepartLightning
def depart_lightning(v):
    dur = 0.42
    b = _buf(dur)
    sub = _tone(dur, _sweep_freq(dur, 45, 120, "exp"), harmonics=[1.0, 0.2], tau=0.16, attack=0.001)
    _place(b, sub, 0.0, 0.3)
    if v == 1:  # подъём-свист, снап вниз, затухающий треск
        _place(b, _chirp(0.15, 550, 1900, curve="exp", harmonics=HARMONICS_BRIGHT, tau=0.07, attack=0.005), 0.0, 0.55)
        _place(b, _zap(0.14, 2100, 260, tau=0.05), 0.14, 0.7)
        _place(b, _crackle(dur - 0.14, 901, [(0.01, 1.1, 0.011), (0.06, 0.6, 0.02), (0.14, 0.3, 0.05)]), 0.14, 0.8)
        _place(b, _chirp(0.07, 720, 430, harmonics=HARMONICS_VOICE, tau=0.03), 0.32, 0.4)  # «пока~»
    elif v == 2:  # зеркальный удар с длинным хвостом, без приземления
        _place(b, _crackle(dur, 902, [(0.02, 1.15, 0.012), (0.08, 0.65, 0.025), (0.18, 0.4, 0.045), (0.30, 0.2, 0.06)]), 0.0, 0.9)
        _place(b, _zap(0.17, 2300, 240, tau=0.065), 0.0, 0.65)
        _place(b, _chirp(0.08, 860, 380, harmonics=HARMONICS_VOICE, tau=0.035), 0.31, 0.35)
    elif v == 3:  # двойной зип наружу
        _place(b, _zap(0.11, 900, 2400, tau=0.045), 0.0, 0.6)
        _place(b, _zap(0.13, 2600, 300, tau=0.05), 0.12, 0.75)
        _place(b, _crackle(dur - 0.12, 903, [(0.01, 1.1, 0.011), (0.07, 0.55, 0.03), (0.16, 0.25, 0.06)]), 0.12, 0.85)
        _place(b, _chirp(0.06, 640, 400, harmonics=HARMONICS_VOICE, tau=0.025), 0.33, 0.35)
    else:  # трельная зарядка вверх, хлопок исчезновения
        for i in range(4):
            _place(b, _tone(0.05, 700 + i * 180, harmonics=HARMONICS_BRIGHT, tau=0.025), i * 0.045, 0.55)
        _place(b, _spark(0.05, 904, tau=0.016), 0.19, 0.9)
        _place(b, _zap(0.13, 2200, 320, tau=0.05), 0.19, 0.6)
        _place(b, _crackle(dur - 0.19, 905, [(0.0, 0.9, 0.014), (0.08, 0.4, 0.04), (0.16, 0.18, 0.06)]), 0.19, 0.75)
    return b


# -------------------------------------------------------------- StartupBoot
def startup_boot(v):
    dur = 0.92
    b = _buf(dur)
    # разгон питания
    _place(b, _chirp(0.26, 170, 720, curve="exp", harmonics=HARMONICS_BRIGHT, tau=0.13, attack=0.01), 0.0, 0.7)
    _place(b, _tone(0.26, _sweep_freq(0.26, 85, 360, "exp"), harmonics=[1.0, 0.3], tau=0.13, attack=0.01), 0.0, 0.4)
    _place(b, _spark(0.03, 1001, tau=0.01), 0.02, 0.5)
    # стадийные блипы Капри
    if v == 1:  # лесенка вверх
        for i, f in enumerate([523, 659, 784, 1046]):
            _place(b, _tone(0.09, f, harmonics=HARMONICS_BRIGHT, tau=0.05), 0.16 + i * 0.10, 0.75)
    elif v == 2:  # прыжок туда-сюда
        for i, f in enumerate([659, 1046, 784, 1174]):
            _place(b, _tone(0.09, f, harmonics=HARMONICS_BRIGHT, tau=0.05), 0.16 + i * 0.10, 0.75)
    else:  # двойной chirp, потом блипы
        _place(b, _chirp(0.09, 620, 990, harmonics=HARMONICS_BRIGHT, tau=0.045), 0.16, 0.8)
        _place(b, _chirp(0.09, 700, 1120, harmonics=HARMONICS_BRIGHT, tau=0.045), 0.26, 0.85)
        _place(b, _tone(0.09, 1318, harmonics=HARMONICS_BRIGHT, tau=0.05), 0.36, 0.8)
        _place(b, _tone(0.09, 1568, harmonics=HARMONICS_BRIGHT, tau=0.05), 0.46, 0.7)
    # глитч-искры: Капри перехватывает загрузку
    _sparkle(b, 100 + v, 0.50, 0.58, count=3, gain=0.22)
    # фирменный мотив: двойной пинг + wink
    _place(b, _tone(0.11, 880, harmonics=HARMONICS_BRIGHT, tau=0.05, attack=0.002), 0.60, 0.95)
    _place(b, _tone(0.18, 1174, harmonics=HARMONICS_BRIGHT, tau=0.08, attack=0.002,
                    vib_rate=22, vib_depth=0.006, vib_delay=0.08), 0.71, 1.0)
    _wink(b, 0.84, 1250, 1620, gain=0.3)
    return b


# ----------------------------------------------------------- ShutdownPowerOff
def shutdown_poweroff(v):
    dur = 0.82
    b = _buf(dur)
    squeak = lambda off, g=0.5: _place(b, _chirp(0.07, 430, 680, harmonics=HARMONICS_VOICE, tau=0.03), off, g)
    click_off = lambda off: _place(b, _spark(0.03, 1103, tau=0.009, bright=False), off, 0.8)
    if v == 1:  # проседающий свип с умирающим вибрато + протест-писк + щелчок
        _place(b, _chirp(0.48, 1150, 170, curve="exp", harmonics=HARMONICS_BRIGHT, tau=0.24,
                         vib_rate=13, vib_depth=0.05, vib_delay=0.20, attack=0.008), 0.0, 0.95)
        _place(b, _tone(0.48, _sweep_freq(0.48, 120, 45, "exp"), harmonics=[1.0, 0.3], tau=0.24), 0.0, 0.35)
        squeak(0.50)
        click_off(0.60)
    elif v == 2:  # проседающие ступени нот, последняя умирает
        for i, f in enumerate([1046, 784, 523, 330]):
            last = i == 3
            _place(b, _tone(0.16, f, harmonics=HARMONICS_BRIGHT, tau=0.09,
                            vib_rate=11 if last else 0, vib_depth=0.07 if last else 0,
                            vib_delay=0.06), i * 0.15, 0.9)
        squeak(0.64, 0.45)
        click_off(0.73)
    else:  # глитч-проседание: свип с выпадениями, потом писк и щелчок
        s = _chirp(0.52, 1250, 150, curve="exp", harmonics=HARMONICS_BRIGHT, tau=0.26,
                   vib_rate=15, vib_depth=0.04, vib_delay=0.25, attack=0.008)
        s = _gate(s, [True, True, False, True, True, False, True])
        _place(b, _bitcrush(s, 5), 0.0, 0.9)
        squeak(0.55)
        click_off(0.65)
        _place(b, _spark(0.08, 1104, tau=0.03), 0.62, 0.25)
    return b


BUILDERS = {
    "arrive_lightning": (arrive_lightning, 4),
    "depart_lightning": (depart_lightning, 4),
    "wake_ping": (wake_ping, 5),
    "cmd_ok": (cmd_ok, 4),
    "cmd_error": (cmd_error, 4),
    "glitch_burst": (glitch_burst, 4),
    "bubble_blip": (bubble_blip, 5),
    "ui_open": (ui_open, 4),
    "ui_close": (ui_close, 4),
    "ui_click": (ui_click, 5),
    "ui_tick": (ui_tick, 4),
    "startup_boot": (startup_boot, 3),
    "shutdown_poweroff": (shutdown_poweroff, 3),
    "tab_switch": (tab_switch, 4),
}


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    total = 0
    for base, (fn, count) in BUILDERS.items():
        assert 3 <= count <= 5, base
        for v in range(1, count + 1):
            name = f"{base}.wav" if v == 1 else f"{base}_{v}.wav"
            _write(name, fn(v))
            total += 1
    # удалить устаревшие файлы, не входящие в новую схему
    keep = set()
    for base, (_, count) in BUILDERS.items():
        keep.add(f"{base}.wav")
        for v in range(2, count + 1):
            keep.add(f"{base}_{v}.wav")
    for fname in os.listdir(OUT_DIR):
        if fname.endswith(".wav") and fname not in keep:
            os.remove(os.path.join(OUT_DIR, fname))
            print(f"removed obsolete: {fname}")
    print(f"total: {total} files -> {OUT_DIR}")


if __name__ == "__main__":
    main()
