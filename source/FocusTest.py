"""Run on Windows with 64-bit Python. No cabinet or real window required."""
import ctypes as c
import os
import struct
import subprocess
import sys

hint = "SDL_JOYSTICK_ALLOW_BACKGROUND_EVENTS"
if len(sys.argv) == 1:
    for mode in ("preview", "default", "enabled", "plugin"):
        env = dict(os.environ, SDL_VIDEO_DRIVER="dummy")
        env.pop(hint, None)
        if mode == "enabled":
            env[hint] = "1"
        subprocess.run([sys.executable, __file__, mode], env=env, check=True)
    sys.exit()

mode = sys.argv[1]
s = c.CDLL(r"C:\vPinball\VisualPinball\SDL364.dll")
for name in ("SDL_CreateWindow", "SDL_GetKeyboardFocus", "SDL_OpenJoystick"):
    getattr(s, name).restype = c.c_void_p
assert s.SDL_Init(0x2220) & 255
if mode != "preview":
    assert s.SDL_CreateWindow(b"test", 100, 100, c.c_uint64(8))
assert not s.SDL_GetKeyboardFocus()
d = c.create_string_buffer(136)
struct.pack_into("<I", d, 0, 136)
struct.pack_into("<4H", d, 12, 6, 11, 0, 1)
device = s.SDL_AttachVirtualJoystick(d)
pad = c.c_void_p(s.SDL_OpenJoystick(device))
assert device and pad
event = c.create_string_buffer(128)

def move(active):
    assert s.SDL_SetJoystickVirtualButton(pad, 4, active) & 255
    assert s.SDL_SetJoystickVirtualHat(pad, 0, active) & 255
    assert s.SDL_SetJoystickVirtualAxis(pad, 4, 24000 * active) & 255
    s.SDL_UpdateJoysticks()
    seen = set()
    while s.SDL_PollEvent(event) & 255:
        kind, _, _, source, index, value = struct.unpack_from("<IIQIBB", event)
        if source != device:
            continue
        if kind == (0x603 if active else 0x604) and index == 4:
            seen.add("button")
        if kind == 0x602 and index == 0 and value == active:
            seen.add("hat")
        if kind == 0x600 and index == 4 and struct.unpack_from("<h", event, 24)[0] == 24000 * active:
            seen.add("axis")
    return seen

move(0)
if mode == "plugin":
    assert not move(1)
    move(0)
    assert s.SDL_SetHintWithPriority(hint.encode(), b"1", 2) & 255
down, up = move(1), move(0)
print(mode, "press/pull", sorted(down), "release", sorted(up), flush=True)
s.SDL_Quit()
if mode == "default":
    assert not down
else:
    assert down == up == {"button", "hat", "axis"}
