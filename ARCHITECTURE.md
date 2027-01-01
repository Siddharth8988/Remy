# Proposed architecture

Status: in use. Written 2026-12-27, updated 2026-12-31 to match the code after M7.

**Recommendation:** one C# / .NET 10 WPF process, a small transparent window that moves around the desktop, and Ollama as a separate local service.

Evidence labels:

- **Tested**: run on this PC with throwaway programs. Those used the built-in .NET Framework 4.8 version of WPF. M1 has since repeated the click, focus, CPU and smoothness tests on .NET 10.
- **Documented**: stated in the vendor documentation linked at the end.
- **Unverified**: must be proven in the milestone named.

## 1. This PC

| Item | Measured |
|---|---|
| CPU | Core i5-13420H, 8 cores, 12 threads |
| Memory | 16 GB installed; **about 4 GB free** with normal apps open |
| Graphics | Intel UHD, sharing system memory |
| Display | 1920x1200 at 150%, plus a 1440x900 monitor at 100% |
| Free disk | C: 40 GB, D: 182 GB, E: 180 GB |
| Installed | .NET SDK 10, Ollama with `qwen3.5:2b`, Node 24, Python 3.14, Git, WebView2 |
| Not installed | Rust; no C++ compiler on the PATH |

## 2. Choice of framework

| Option | Click-through around the character | Windows access | Decision |
|---|---|---|---|
| **.NET 10 + WPF** | **Automatic for each pixel** (tested) | Direct, including Windows Runtime APIs | **Chosen** |
| Electron | Its docs say transparent areas cannot be clicked through. Workaround: switch the whole window with `setIgnoreMouseEvents` | Needs native add-ons for window tracking | Rejected |
| Tauri 2 | Per-pixel behaviour not confirmed in the docs read | Good through Rust, but needs a Rust toolchain | Rejected |
| WinUI 3, Godot, raw Win32 | Not tested | Varies | Not pursued; WPF already passed the key tests |

Most of the difficult work is Windows integration, and C# reaches those APIs directly. .NET 10 is the long-term release, supported until November 2028. The runtime should need no third-party packages.

Electron and Tauri memory use was **not measured**, so memory is not claimed as a reason.

## 3. Test results

| Question | Result |
|---|---|
| Does a click on the otter reach the otter? | Yes |
| Does a click on a transparent area reach the app below? | Yes; Windows also documents this |
| Does showing the pet steal keyboard focus? | No |
| Can the pet be hidden from its own screenshots? | Yes, with `WDA_EXCLUDEFROMCAPTURE` |
| Can the pet sit behind another app's window to peek? | Yes. It loses "always on top", which must be restored afterwards |
| Cost of finding all usable windows | 3 ms for 247 windows |
| CPU: still / animating at 8 fps / animating and moving | 0% / 0.3% / 1.1% of the whole machine |
| Memory | 106-120 MB with a plain shape, no artwork |
| Smoothness | 39 moves per second with a basic timer. **Now 60**, matching the screen, timed by the Windows compositor (`DwmFlush`). WPF's per-frame event dropped to 48 once sprites were changing |
| Is `Ctrl+Alt+Space` available? | **No. Another program already owns it** |
| Notifications without an app package | Polling works. **The change event fails** (`0x80070490`), also when run outside the Claude app |
| Offline speech with mouth-shape events | Yes: 14 mouth events for "Something popped up!" |
| Idle time, CPU load, full-screen state | All readable |

## 4. Structure

```text
Remy.exe (one process)
  UI thread    Overlay window -> Animator -> Behaviour -> Motion
               Window tracker, activity monitor, bubble, tray icon
               Settings window, shortcuts, chat window -> assistant
  Background   Frame clock, taskbar icon search
               Tools and file search, each action on a thread of its own
               Later: notification poll
        |
        +-- http://127.0.0.1:11434 -> Ollama (separate process)
```

One application project and one test project. The 18 modules in the spec become files, not separate libraries. So far every file sits directly in `desktop/Remy`; the areas below only group them:

| Area | Contains | Spec modules |
|---|---|---|
| `Overlay` | Pet window, bubble, tray icon | 1, 2 |
| `Character` | Animation, states, behaviour, motion | 3, 4 |
| `Desktop` | Window tracking, activity, notifications, hotkeys | 5-8 |
| `Assistant` | Ollama, tools, permissions, file search, screen capture | 9-13 |
| `Audio` | Speech in, speech out, sound effects | 14-16 |
| `App` | Settings, memory, logs, startup | 17, 18 |

| File | Job |
|---|---|
| `Animator`, `Sprites` | Which frame shows, and loading the art |
| `Behaviour`, `WakeUp` | What Remy does next, reactions to clicks and the cursor, the greeting |
| `Body`, `Motion` | Where Remy is, trips, falling and jumping |
| `Desk`, `Roam` | The edges Remy can stand on, and where it goes next |
| `WindowTracker`, `TaskbarIcons`, `Signals` | Reading Windows: window positions, icon positions, activity |
| `Settings`, `SettingsWindow`, `Shortcut`, `Startup` | What the user chose, the window to change it, shortcuts, and starting with Windows |
| `Ollama`, `Conversation`, `Memory` | Talking to the model, what it gets to see, and the facts the user asked to keep |
| `ChatWindow` | The chat box: questions, answers, status and the memory editor |
| `Requests` | Simple rules that turn clear requests into a tool call without the model |
| `Tools` | The list of tools, the checks, the risk levels, the approval and the time limits |
| `Paths`, `TextFile`, `FileSearch` | Which files Remy may touch, editing text safely, and finding files by name |
| `Computer`, `RecycleBin` | The Windows side: Start menu, opening, switching windows, deleting. Tests use a pretend one |
| `ActionLog` | One line for each action |
| `SavedFile` | Reading and writing the JSON files, with a backup of damaged ones |
| `PetWindow`, `BubbleWindow`, `OverlayWindow`, `FrameClock` | The windows on screen and the movement clock |

The first four rows make no Windows calls except to load images, so tests can run them without a desktop.

**Key rule:** the character never waits for the assistant. The chat window only tells it which pose to hold and what to say (`PetWindow.Talk`). The network calls are asynchronous, so they share the UI thread without blocking it. If Ollama is missing or crashes, Remy keeps living.

## 5. Character

### Window

The pet window is a little wider than the character, not a full-screen overlay. The empty sides make room for the long poses and let clicks through. It never takes focus and does not appear in the taskbar. Chat opens in a normal window that can take focus.

At 150% scaling, a 192x208 frame looks sharpest at 128x139 logical units, where one image pixel is one screen pixel. Larger sizes will look softer unless the art is made larger. Long poses, such as walking on all fours, use 256x208 frames.

### Animation and movement

- A state table lists each state's frames, timing, allowed next states and whether it can be interrupted.
- Movement is separate from frames. Position, velocity, gravity and landing decide where Remy is; the state decides how it looks.
- The movement clock runs only while Remy moves. Otherwise a slow timer changes frames. While Remy is hidden or the PC is locked, only a check every 2 seconds runs, to notice when it can come back.
- Sprite sheets cannot truly blend, so transitions use short linking poses. A decoded base sheet takes about 14 MB of memory.

### Mapping the pet skill's rows

| Skill row | Use in Remy |
|---|---|
| idle, running-right, running-left, waving, jumping | Same meaning |
| failed | Confused or AI unavailable |
| waiting | Asking for confirmation |
| running (means "working", not legs running) | Focused |
| review | Curious, watching |
| 16 look directions | Deferred: art is now made row by row in Gemini, not with the skill |

Needed first as extra rows: sleep, wake with stretch and yawn, thinking, speaking, sit, climb and hang, groom, pebbles. Fishing, floating ring, juggling, rolling and headband come afterwards.

### Walking on windows

1. List the visible windows from front to back, skipping minimised and hidden ones.
2. Take each window's visible top edge and remove any part covered by windows in front.
3. Use the remaining edges, plus the top of the taskbar, as ground.
4. Update when windows move, using Windows events instead of constant polling.
5. If the ground disappears, Remy falls to the next surface.

A trip is a list of steps, each with a pose, a spot and a wait. `Roam` picks one that is possible now, and `Body` carries it out. If a window involved moves or closes, the trip ends. To look around a window, Remy stays in front of everything but hides the part of itself that would be behind it.

Taskbar icons are found through Windows UI Automation, by position only. It can take a tenth of a second, so it runs in the background, at most every 30 seconds.

**Limit:** a maximised window has no usable top edge. If you mostly work maximised, Remy will mainly use the taskbar edge and screen corners.

### Behaviour

- **Active** or **Idle** comes from time since last input, with CPU load as an extra signal. A delay prevents rapid switching.
- The next activity is a weighted random choice with cooldowns, limited to what is possible now.
- One click on a sleeping Remy is a pat. Three clicks within 3 seconds wake it.
- The cursor position is checked 5 times a second, or 25 times when it is close. The idle art is split into two layers (`art/cut_face.py`), so the eyes and nose can follow it.
- Remy hides when a window fills the whole screen it is on, during a presentation, or while the PC is locked. Windows' own full-screen signal is not enough: it ignored the second monitor in testing.

## 6. Assistant

### Model

`qwen3.5:2b` exists in Ollama's library. The page lists text **and image** input, tool use and thinking, at 2.7-3.1 GB. A separate vision model is therefore not needed. It read a made-up code error correctly in M0; its quality on real screenshots is **unverified** (M8).

- Load the model when chat opens, not at startup. Unload it after 5 idle minutes with `keep_alive`. Loading takes about 6 seconds.
- Use a 4096-token context and turn thinking off for ordinary chat. The temperature is 0.2, because the model makes things up at its default of 1.
- Stream replies, allow cancelling, and use timeouts. Cancelling closes the connection, which also stops Ollama's work.
- Send only the latest 6,000 characters of the conversation, so that the memory and the reply fit too.
- If the model is missing, say so. Never switch models silently.
- `OLLAMA_NO_CLOUD=1` would keep the whole service local. It is not set, as the user chose; Remy only asks for a local model.

### Tools and permissions

The model can only ask for a named tool with typed arguments. There is no shell or PowerShell tool. Our code, not the model, sets each tool's risk level.

| Level | Examples | Rule |
|---|---|---|
| 1. Read-only | Search files, read the active window title | Runs |
| 2. Reversible | Open an app, file or folder; switch window; browser search; open a website by its address | Runs if the target is valid |
| 3. Persistent | Create, rename, move or edit a file | Shows the exact action and asks |
| 4. Destructive | Delete (Recycle Bin only) | Always asks, every time |

- Opening `.exe`, `.bat`, `.ps1` and similar files counts as level 4. Remy has a list of safe types; anything else counts as a program. Normal apps launch from the Start menu list, without its installers and web links.
- Each action has a timeout (20 seconds) and a line in a local log. A change that has begun is not stopped halfway; if it takes too long, Remy says that it may still finish.
- Level 3 and 4 work only in folders the user chose in Settings, and everything is checked again after the approval.
- The model gets the tools only when the request sounds like an action, because they make each reply about 6 seconds slower. It may only point at names that the user typed.
- The result comes from our code, not from the model. Results, file names and file contents never go to the model, so nothing written in them can give it orders.
- Changing Windows settings and installing software are not built in version 1. Remy can open the relevant Settings page.
- **Text on screen is untrusted.** A web page could contain instructions aimed at the model, so requests that include a screenshot get no tools at all.

### Screen understanding

It runs only on request. Remy shows an indicator, captures the active window, and keeps the image in memory only. Small models often misread small text, so the built-in Windows text recognition (English is installed) will supply the text alongside a reduced image.

### File search

Windows Search returned results for C: but **none for D: or E:**, and your projects are on E:. A direct scan covered all of E: (130,000 files) in 1.4 s and D: in 0.2 s. A later scan may be slower if the disk cache is cold.

Search therefore scans on request and keeps no index of its own. Since M7 it does the same for C:, instead of using Windows Search: without `node_modules`, `.git`, Windows and program folders, all three drives take about 0.4 s, or 1 s the first time. It searches names only, not contents.

## 7. Windows integration

| Feature | Approach | Caution |
|---|---|---|
| Startup | A per-user `Run` registry entry, controlled from settings | Windows may delay it |
| Hotkeys | `RegisterHotKey`; a failure is shown as a conflict | F12 and Windows-key combinations are reserved |
| Notifications | Poll every few seconds; compare IDs only, never read the text | The docs ask for an app-package capability, so this could change. Fallback: a small identity package |
| Pointing at a notification | Point to the lower-right corner | No API for the pop-up's position was found, so this is approximate |
| Speech output | Built-in offline voice, raised in pitch | Whether it sounds cute is your call |
| Speech input | Push-to-talk, or "Hey Remy" when turned on (how to spot it offline is **unverified**, M10), with local `whisper.cpp`, base model | Windows' own API needs an app package, and its free dictation is online |

Settings and memory are plain JSON files in `%LOCALAPPDATA%\Remy`, and the action log is a text file there. Screenshots, recordings and notification text are never saved.

## 8. Feasibility

| Feature | Verdict |
|---|---|
| Overlay, animation, movement | **Good.** 60 updates per second at about 2% CPU |
| Walking on and peeking behind windows | **Good**, but limited with maximised windows |
| Startup, tray, settings, file search, app launching | **Good** |
| Hotkeys | **Good**, but the default shortcut must change or be freed |
| Notification reactions | **Fair.** Works by polling; position is approximate |
| Text chat | **Good.** First words in about 1 s, 20 tokens per second |
| Screen questions | **Fair.** 19-36 s each |
| Model choosing tools | **Fair.** 17 of 20 correct, about 7.5 s each; simple rules go first |
| Voice input | **Fair.** About 390 MB more while listening |
| All 23 animated states | **Main schedule risk.** The art is the largest job |

### Memory

| Part | Estimate |
|---|---|
| Remy | 0.08 GB private, 0.14 GB in use, measured with all art |
| Model loaded, 4096-token context | 2.2 GB, reported by Ollama |
| Voice input, only while listening | 0.4 GB |
| **Total** | **About 2.7 GB** |

With the model loaded and normal apps open, 3.7 GB was still free. Ollama ran entirely on the CPU.

## 9. Main risks

| Risk | Response |
|---|---|
| No image tool here | Build the engine with a numbered test sheet; make the art in Gemini |
| 2B model chooses the wrong tool | Confirmed in M0 (17 of 20). Simple rules handle clear requests first |
| Switching to another app is blocked by Windows focus rules | **Tested** in M7: it works right after typing in the chat. When Windows refuses, Remy says so |

## 10. Sources

- Windows: [layered windows](https://learn.microsoft.com/en-us/windows/win32/winmsg/window-features), [RegisterHotKey](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-registerhotkey), [SetWinEventHook](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setwineventhook), [window attributes](https://learn.microsoft.com/en-us/windows/win32/api/dwmapi/ne-dwmapi-dwmwindowattribute), [capture exclusion](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setwindowdisplayaffinity), [notification listener](https://learn.microsoft.com/en-us/windows/apps/develop/notifications/app-notifications/notification-listener), [full-screen state](https://learn.microsoft.com/en-us/windows/win32/api/shellapi/ne-shellapi-query_user_notification_state), [Run key](https://learn.microsoft.com/en-us/windows/win32/setupapi/run-and-runonce-registry-keys), [speech recognition](https://learn.microsoft.com/en-us/windows/apps/develop/input/speech-recognition)
- Ollama: [qwen3.5](https://ollama.com/library/qwen3.5), [chat API](https://docs.ollama.com/api/chat), [GPU](https://docs.ollama.com/gpu), [Windows](https://docs.ollama.com/windows), [FAQ](https://docs.ollama.com/faq)
- Other: [.NET support policy](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core), [Electron window limits](https://www.electronjs.org/docs/latest/tutorial/custom-window-styles), [whisper.cpp](https://github.com/ggml-org/whisper.cpp), [Classroom scopes](https://developers.google.com/workspace/classroom/reference/rest/v1/courses.courseWork/list)
