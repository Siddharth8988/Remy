# Implementation plan

Status: M0 measured, M1 to M7 done (2026-12-31). M8 is next. See [ARCHITECTURE.md](ARCHITECTURE.md) for the reasons behind these choices.

## Rules

- Code is pushed to `github.com/Siddharth8988/Remy` (public), only when asked. Not to the old `remy-productivity` repository.
- Each milestone ends with a working app and a test you can repeat.
- Logic gets automated tests. Windows behaviour gets a short manual checklist.
- A feature is not done because its button exists. No placeholder buttons.
- `backend/` stays untouched.

## Order

```text
M0 checks --> M1 overlay --> M2 animation --> M3 behaviour --> M4 windows
                 |               |
                 |               +--> ART (separate track)
                 +--> M5 settings --> M6 chat --> M7 tools --> M8 screen
                             |           |
                             |           +--> M10 voice (speech input)
                             +--> M9 notifications
                                        everything --> M11 release
```

## M0: Setup and AI check

**Status: done, with one miss.** .NET SDK 10.0.405 and Ollama 0.40.26 are installed; `qwen3.5:2b` is stored on D:.

| Test | Pass | Result |
|---|---|---|
| First words of a short reply, model already loaded | Within 5 s | **Pass:** 0.7-1.0 s |
| Reply speed | At least 5 tokens per second | **Pass:** 20 |
| Question about a screenshot | Within 45 s and correct for 4 of 5 | **Partial:** correct in 19 s (960 px wide) and 36 s (1280 px), but on one made-up code error only. Real screens are tested in M8 |
| Correct tool chosen for 20 sample commands | At least 18 | **Miss:** 17, about 7.5 s each |
| Free memory while the model is loaded | At least 0.5 GB | **Pass:** 3.7 GB |

The model ran on the CPU only and was already loaded when the test began, so first-load time was not measured then. In M6 it took 6.4 s.

**Consequence:** the wrong choices were a PDF search sent to the web, a delete turned into a search, and a folder request turned into a screen look. M7 will therefore handle clear "open", "find" and "delete" requests with simple rules first, which also avoids the 7.5 s wait.

## M1: Living window

**Status: built.** Code is in `desktop/`. Movement timing was reworked in M2.

```powershell
dotnet run --project desktop/Remy -c Release
dotnet run --project desktop/Remy.Tests
```

`dotnet run` closes Remy together with its terminal. To keep Remy open, build it and start the program itself:

```powershell
dotnet build desktop/Remy -c Release; Start-Process desktop/Remy/bin/Release/net10.0-windows/Remy.exe
```

Transparent window, tray icon with hide and exit, dragging, falling, single instance, correct scaling.

**Automated:** position stays inside the screen's working area.
**Manual:** clicks around Remy reach the app below; typing elsewhere is never interrupted; hide and exit work.
**Done when:** movement reaches 55 or more updates per second and CPU use is near zero while still.

**Results after M2:** 60 updates per second, matching the screen, longest gap 35 ms; CPU 1.6% moving and 0.03% idling; 61 MB private memory (115 MB working set). Clicks beside the shape pass through, focus is never taken, a second copy exits, and dragging works between a 150% and a 100% monitor. The tray menu has not been clicked in a test.

## M2: Animation engine

**Status: built.** All 17 poses in the art guide are defined. The app loads one image per pose from `desktop/Remy/Sprites/`; a pose without an image shows numbered test frames. The idle artwork is in.

Sprite loader, state table, transitions, wake-up sequence and time-based greeting bubble.

**Automated:** every state can be entered and left; illegal transitions are refused; frame timing is right; greetings do not repeat on consecutive days.
**Done when:** the full wake-up sequence plays and can be interrupted safely.

**Results:** 32 automated checks and 5 live checks pass. The 16-second wake-up survived being dragged and hidden halfway; hiding pauses it. Drawing new frames had slowed movement to 48 updates per second, so movement now follows the Windows desktop refresh instead of WPF's frame event.

**Left for later:** run-left mirroring and falling poses (M4), bubble tail (M6).

## ART: Character artwork

Can run alongside M3-M10. **In progress with Gemini.** The first base otter is `art/base.png`; the prompt and list of rows are in [art/CHARACTER.md](art/CHARACTER.md). The reference has no thinking pose; send that illustration if you have it.

1. Base otter. You approve this before anything else is made.
2. Standard rows: idle, run, wave, jump, confused, ask, focus and curious. Look directions are deferred.
3. First extra rows: sleep, wake, thinking, speaking, sit, climb and hang, groom, pebbles.
4. Later rows: fishing, floating ring, juggling, rolling, headband.

**Done when:** every row passes our size, spacing and transparency check, and you agree that every row shows the same otter.

## M3: Behaviour

**Status: done.**

Active and idle modes, activity monitor, weighted activity choice with cooldowns, pat, triple-click wake, hiding for full-screen apps.

**Automated:** a simulated day shows no immediate repeats and respects cooldowns; brief CPU spikes do not flip modes; one click pats and three clicks wake.
**Done when:** Remy runs for two hours without help, stuck states or interruptions.

**How it behaves:** the PC counts as quiet after 90 seconds without input. Remy then does something every 6-20 seconds: grooming, pebbles, looking around or a four-minute nap. While you work it waits 8-20 seconds between activities and never starts a nap. Sustained CPU load above 60% makes it look focused. Three clicks within 3 seconds wake it, in about 3 seconds; waking by itself takes 6.4.

**Results:** the automated checks include 20 simulated days with no back-to-back repeats, broken cooldowns or stuck states. Real clicks were tested on the desktop. Remy hides for a full-screen window on its own screen, on either monitor, and stays for one on the other screen or for a maximised window.

Locking the PC hid Remy and unlocking brought it back.

**Two-hour run (2026-12-29, 20:12-22:12): passed.** 120 of 120 checks responding; private memory 57-62 MB and falling slightly; CPU 0.04% on average; no stuck states. The longest plain idle was 3 minutes, on a quiet PC. The run used the build before most of the artwork was added.

**Not tested:** the focused look on a genuinely busy PC.

## M4: Life among windows

**Status: done (2026-12-30).**

Window tracking, surfaces, walking, jumping, falling, sitting, climbing, hanging, peeking.

**Also in this milestone:**

- Mirror `run-right` for running left.
- Lower the bubble when Remy lies down; "z z z" floats too high above the sleeping art.
- Slow the wake animation (about 3 s now) so the eye rub, stretch and yawn can each be seen.
- Every pose has its own art. The long poses use 256 px cells, so Remy's window is wider than its body; the empty sides let clicks through.
- Added on request: the eyes and nose follow a near cursor, short chases, being picked up, and landings after a long fall.
- Touch taskbar icons curiously. Desktop icons are left out.

**Automated:** visible-edge calculation for overlapping, maximised and off-screen windows; jump paths land where intended.
**Manual:** move, minimise and close the window under Remy; test two monitors if available.
**Done when:** Remy never floats, gets lost off-screen or covers a window's buttons for long.

**How it behaves:** Remy goes on all fours for walks longer than two and a half times its width, and on two legs for shorter ones. It moves among the windows whether you are working or not (changed on request, 2026-12-31; it used to wait for 90 quiet seconds, so it was hardly ever seen). It hides half off the screen in a bottom corner, reaches for taskbar icons without clicking them, walks, jumps to an edge within reach, climbs the side of a taller window, or peeks over the window it stands on. It rides along when that window moves, and falls when it closes, minimises, maximises or gets covered. It avoids stopping on another window's buttons, and leaves after about six seconds if it ends up there.

**With the cursor:** while Remy stands idle, its eyes and nose follow a cursor within about two and a half body widths. When a near cursor gets away, one time in two it runs after it for up to five seconds, at most every 30 seconds, and never off its surface. When the cursor comes close, one time in three it goes for it, at most every 90 seconds. If the cursor lands on Remy before it has really run, it is startled at once instead. A click makes it giggle, and more clicks keep it laughing. Picked up, it holds on to the cursor or dangles by the scruff, and swings. After a fall of more than half the screen it lands on all fours, or one time in four hurts itself and complains.

**Results:** the automated checks include 8,000 simulated trips among windows that open, move and close. `dotnet run --project desktop/Remy.Tests -- --live-windows` repeats the manual list on a real window: landing, riding along (at most 8 px behind), minimising, closing and touching a taskbar icon. `--live-play` does the same for the cursor behaviour, with a pretend cursor. Movement is 60 updates per second; CPU 2.1% moving and 0.4% still.

`--live-screens` carries Remy to every monitor (tested at 100% and 150%) and checks that it gets off a window's buttons by itself; that took 9 seconds.

`--live-alone` leaves Remy to its own choices for four minutes and logs them.

## M5: Settings, startup and shortcuts

**Status: done (2026-12-31).**

Saved settings, start with Windows, configurable shortcuts for wake and hide. Conflicts are reported clearly.

**Moved:** the shortcuts for chat and cancel come with M6 and the one for mute with M10, because there is nothing for them to do yet.

**Automated:** settings survive a restart; a damaged settings file is backed up and replaced with defaults; F12 and Windows-key combinations are refused.
**Done when:** startup works after a real sign-out, and an occupied shortcut gives a helpful message.

**How it behaves:** "Settings..." in the tray menu opens a small window. `Ctrl+Alt+R` wakes Remy, and also brings it back when hidden from the tray. The hide shortcut is empty until you choose one. A shortcut needs at least two of Ctrl, Alt and Shift, so that keys like Ctrl+C keep working in other apps. If a shortcut is already taken when Remy starts, a tray message says so.

Shortcuts are saved in `%LOCALAPPDATA%\Remy\settings.json`. Starting with Windows is not in that file; the `Run` registry entry itself is the setting. It points to the `Remy.exe` that was running when you saved, so turn it on from the Release build: `desktop\Remy\bin\Release\net10.0-windows\Remy.exe`. Do not delete or move that folder while it is on.

**Results:** the automated checks cover the list above, plus a file that is in use, shortcuts that are taken or swapped, and turning startup on and off under a separate test key.

The Release app was then checked live by a script: the window opens from the tray menu; F12, a Windows-key combination and a shortcut held by another program each give their message and save nothing; both shortcuts work; settings and startup survive a restart; a damaged file is replaced and backed up. The live tests from M2 to M4 still pass.

The user then confirmed it with Remy started from their own terminal, including a real sign-out and sign-in.

**Not tested live:** the tray message for a shortcut that is already taken when Remy starts.

**Added on request (2026-12-31):**

- Called while it rests, Remy hops, looks around or waves along with its answer. When it is doing something else it only answers.
- Hiding, by shortcut or from the tray, makes it wave "Bye bye!" for 1.4 seconds first. Asked again meanwhile, it hides at once; called meanwhile, it stays. A sleeping Remy only mumbles, and one in the air or in your hand only says it.
- Brought back, it drops in from the top of the screen, lands on its feet and waves. After a full-screen app it still just carries on where it was.

`--live` now checks these too.

**Behaviour changes on request (2026-12-31):**

- **Sitting:** Remy also sits on the taskbar, as a rest of about 40 seconds. It mostly sits still, with a blink, a look down or a swing of the legs at random moments.
- **Windows:** on a window, it prefers another window to the taskbar. Half of its landings lead straight to another jump, up to three times.
- **Curious:** it is now always about the window you work in. Remy holds its edge and looks around a side or over the top. For a maximised window it looks in from the side of the screen; if the window is out of reach, it goes somewhere else.
- **Grooming and pebbles** take 8 and 10 seconds. A click while grooming is enjoyed; a click while playing makes it drop the pebble.
- **Waking up on a window** it was carried to while asleep is a surprise.

`--live-moods` checks these on a real window. All live suites pass. Left alone for four minutes, Remy sat twice, walked and hid in a corner; the waits between activities were shortened after that run.

## M6: Conversation

**Status: done (2026-12-31).**

Ollama connection, thinking animation, speech bubble, expanded chat, cancel, shortcuts for chat and cancel, status display and local memory with view, edit and clear.

**Automated:** a fake server covers success, slow reply, dropped connection, missing model and cancel.
**Manual:** stop Ollama during a reply.
**Done when:** Remy keeps moving smoothly during a reply and explains every failure.

**How it behaves:** `Ctrl+Alt+C`, or "Chat..." in the tray menu, opens a small box beside Remy. Remy thinks, then says the answer in its bubble, which now has a tail. "More" shows the whole conversation; an answer over 160 characters, or one given while Remy is hidden, opens it by itself. `Ctrl+Alt+X`, Escape, Stop or closing the box stops a reply. Both shortcuts can be changed in the settings.

**Status and failures:** the box says whether Remy is getting ready, ready, thinking or answering. Ollama not running, a missing model, a lost connection and a wait that is too long each get their own message, and Remy looks confused. A wait is too long after 2 minutes without a first word, or 30 seconds in the middle of a reply. A question that got no answer goes back into the box.

**Memory:** Remy keeps only what the user asks for with "remember that ...", which works without the model. The "Memory" button shows the facts, one per line, to edit or clear. They are saved in `%LOCALAPPDATA%\Remy\memory.json`, up to 2,000 characters. Conversations are not saved; they last until Remy closes.

**Results:** the automated checks use a fake server for the list above and for errors, nonsense, empty replies and stalls. `--live-chat` checks the windows with that server. `--live-ollama` uses the real one: first words after 3.3 s, 59 updates per second with a longest gap of 40 ms while Remy hopped during a real reply, and a clear message when Ollama was closed halfway.

The user then confirmed the Release app: an honest answer about the screen, a long story that opens the conversation and can be stopped, memory after a restart, the message when Ollama is closed, and the new shortcuts in the settings.

**Not tested:** a missing model with the real Ollama.

**Older live suites:** all pass except `--live-alone`, where Remy set off only once in four minutes. On a PC nobody touches, a simulation gives fewer than two outings in 4 of 10 runs, nearly always because of a nap. The check now accepts a nap. All live suites with the pretend Ollama passed on 2026-12-31.

**Honest answers:** at its own temperature of 1, the model made up what was on the screen and promised reminders. Remy now uses 0.2 and gives the model exact sentences for what it cannot do yet. Eight sample questions were then answered correctly, but a model this small can still be wrong.

**Not changed:** `OLLAMA_NO_CLOUD` is not set, as the user chose. Remy only asks for `qwen3.5:2b`, which runs on this PC.

**Animation fixes on request (2026-12-31):**

- **Around a window's side:** Remy leans its cheek on the edge and holds it with both paws. Before, the two arms in the art showed next to the two paws on the edge, four in all. Looking over the top had the same fault.
- **Taskbar icons:** on all fours, Remy reaches down and pats the icon for about five seconds. Before, it stood above the icon and reached into the air beside it for two. In a simulation of an hour it pats about 28 icons with a maximised window, and 4 with two open windows, because it then prefers the windows.
- **Tickling:** the first click always makes it giggle when it stands or sits around. Before, for a few seconds after a walk it only said "Hehe!".

## M7: Tools and permissions

**Status: built (2026-12-31).** The user has created and deleted a file with the Release app, in a folder of their own; the action log shows both.

Open apps, files and folders; switch window; search files and the web; create, rename, move, edit and recycle files with confirmation; action log.

**Automated:** nothing at level 3 or 4 runs without approval; unknown tools, bad arguments and path tricks are refused; timeouts work.
**Manual:** open VS Code and Chrome, find a file on E:, decline a deletion and confirm nothing changed.
**Done when:** every permission test passes. This is a safety gate, with no exceptions.

**The user's choices:** the approval is a card in the chat box with buttons, and typing "yes" does not count. Remy may change files only in folders chosen in Settings, and that list starts empty. Editing means adding text at the end or replacing exact words. The log keeps everything with full paths.

**How it behaves:** clear requests go through simple rules and start at once: open, find, search the web, switch, delete, rename, move, add, replace and create, and "open X and Y". Other requests that sound like an action go to the model with the tools, which takes 7 to 9 seconds. Everything else is ordinary chat, as fast as before. When several things match, Remy lists them and asks for a number.

**Approval:** the chat shows the exact path and change, and Remy holds its Ask pose. The cursor starts on "No", so Enter means no. Escape, closing the chat and two minutes without an answer also mean no. The "Yes" button only works after 0.7 seconds, so that a click meant for something else cannot approve. After a yes, Remy checks everything again and stops if the file changed meanwhile.

**Limits:**

- One file at a time, and never folders. Existing files are never replaced.
- New files are plain text only, not scripts. Editing works on text files up to 1 MB and keeps their encoding.
- A file that does not fit in the Recycle Bin is not deleted.
- File types that Remy does not know count as programs and ask before opening. So does Python code.
- Changes inside Windows, program and app data folders, hidden files, folders such as `.git`, and links to other places are refused, also in a chosen folder.

**The log** is `%LOCALAPPDATA%\Remy\actions.log`, opened with "Action log..." in the tray menu. It has the time, action, level, full path and result, also of what was refused, for the last 1,000 actions. It never has file contents.

**YouTube, from the user's action log (2027-01-01):** "search for Golden brown in YouTube", also after "open Chrome and", opens YouTube's own search page; "search up ..." searches the web. Before, Remy looked for an app with that whole sentence as its name. It cannot start a video and says so.

**Taskbar icons, on request (2027-01-01):** Remy now lies down on its stomach beside an icon picked by chance, rests a moment, reaches over the edge with one arm, pats the icon three times and gets up, in about five seconds. Before, it stood on all fours with one arm stretched like a stick. Not yet seen on the real taskbar, only in a drawing of one.

**Results:** 494 automated checks pass, 298 of them new, with a pretend Windows and temporary folders. They cover every level 3 and 4 action with no, no answer, a late answer and a stop; 32 bad requests; 12 bad web addresses; 40 path tricks, each through six actions; time limits; and one real trip to the Recycle Bin. Breaking the approval step on purpose made the tests fail.

`--live-tools` uses real windows. On this PC it opened Antigravity IDE and Chrome, brought Chrome to the front, found a file on E: in 0.1 s, and declined a deletion without any change. `--live-chat` now also checks the approval card with real keys, and that Remy stays at 60 updates per second while a tool is slow. The other live suites pass, except the two below that were not run.

**The model:** with the real one, about 30 sample requests led to no unapproved or false action. It is still weak: it often answers instead of acting, or searches where it should edit. Remy never shows its words around an action, and corrects it when it claims one.

**Added after the user's first try (2027-01-01):** "open youtube.com" and "search for youtube.com" open the website in the default browser. Before, Remy looked for a file with that name. Asked to do something inside an app, such as choosing a browser profile or guest mode, Remy now says that it can't, instead of letting the model talk around it. "Open an image from Art folder from K3 folder in D drive" now looks in exactly that folder, for any image. Before, the model dropped the folder and searched every drive for the word "image". Remy also knows videos, songs, PDFs, documents, spreadsheets and presentations as types, but only together with a folder or drive. Small words at the start, as in "and go to google.com", no longer send a clear request to the model. When the model answers an order without doing anything, Remy says that it did nothing and gives examples, instead of showing the model's words.

**Also fixed:** near the border between two monitors with different scaling, Remy's bubble took the keyboard away from the chat. This was already so in M6. The first version of this fix made Remy ignore the mouse, so the user could not pick it up (2027-01-01). Clicks are now let through: 40 of 40 drags with a real mouse worked, also from another app. `--live` now picks Remy up, lets go and clicks it with the real mouse, which no test did before.

**Not tested:** opening a website in the real browser; VS Code, because it is not installed here; the chosen folders after a restart of Remy; the "Add folder..." window; a screen reader on the approval; a file too large for the Recycle Bin. `--live-ollama` and `--live-alone` were not repeated.

## M8: Screen understanding

Capture on request, visible indicator, text recognition and image question.

**Automated:** no capture without a request; image requests carry no tools; nothing is written to disk.
**Manual:** an error message, some code, a web page, and a page containing hostile instructions.
**Done when:** Remy is absent from its own captures and results match the M0 quality.

## M9: Notifications

Permission request, polling, turn and point, short bubble.

**Automated:** a new ID causes one reaction; old and dismissed ones cause none; notification text is never accessed.
**Done when:** Remy reacts within about 3 s, and refusing permission disables the feature cleanly.

## M10: Voice and sound

Speech output with mouth movement, push-to-talk input, sound effects, separate volumes, and mute with its shortcut. Sound files need a source and licence.

**"Hey Remy" (added on request, 2026-12-31):** call Remy by voice, then say a command in your own words, without touching the keyboard.

- It is a setting, off until you turn it on. While on, the microphone stays open and a sign on screen shows it. Sound is processed on this PC only and never saved.
- After the call, Remy listens until you stop speaking, then treats the words like typed ones. It can do what chat and the M7 tools can do, with the same permission rules.
- Remy repeats what it understood before anything that needs approval. Whether approval can be spoken is still to be decided.
- The user's list of commands, with several ways to say each, becomes the test set. Clear commands go through simple rules first, the rest to the model. Unclear ones make Remy ask, not guess.
- **To check first:** how to spot "Hey Remy" offline, with its CPU use, missed calls and false alarms.

**Automated:** mute silences everything; the microphone closes on release, cancel and error, and when "Hey Remy" is turned off or Remy is muted; the listed commands lead to the right action.
**Done when:** voice works offline and the microphone is on only while the key is held or "Hey Remy" is turned on, and always visibly.

## M11: Release

Installer, remaining animations, long test and final documentation.

**Done when:** an 8-hour run shows no steady memory growth or crash, install and uninstall are clean, and all 20 completion criteria are checked on this PC.

## Completion criteria

| Spec criteria | Milestone |
|---|---|
| 1 launches, 20 reliable on this hardware | M1, M11 |
| 2 startup, 10 shortcuts, 19 saved settings | M5 |
| 3 wake-up animation, 4 consistent identity | M2, ART |
| 5 idle behaviour | M3 |
| 6 thinking animation, 11 Ollama, 12 answers questions | M6, ART |
| 7 moves around, 8 interacts with windows | M1, M4 |
| 9 notifications | M9 |
| 13 understands screenshots | M8 |
| 14 apps, 15 files, 16 internet, 17 permissions | M7 |
| 18 voice and sound | M10 |

## Decisions made

1. **Framework:** .NET 10 with WPF. You approved installing its SDK to build Remy.
2. **Artwork:** made with Gemini from your reference image (replaces the Codex pet skill).
3. **Shortcut:** `Ctrl+Alt+R` by default.
4. **Old backend:** kept untouched and disconnected (proposed default; tell me if you disagree).
