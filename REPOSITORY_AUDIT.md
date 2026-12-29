# Repository audit

Audited 2026-12-27 at commit `b2463cf` (branch `main`, 3 commits, last dated 2026-06-30).

**Verdict:** this is an unfinished cloud API backend for a student-deadline assistant. It contains no desktop app, user interface, artwork, animation or Windows code. The desktop pet is a new build. The otter idea carries over; almost none of the code does.

**How it was checked:** every source file was read and all 13 pass `node --check`. The server was not run and its dependencies were not installed, because it needs Google credentials that are not in the repository. Findings marked *(by reading)* follow from the code but were not reproduced.

## What is there

| Path | Purpose | State |
|---|---|---|
| `backend/src/server.js` | Express 5 server: `/health`, `/api/auth`, `/api/tasks`, `/api/chat` | Looks complete |
| `backend/src/config/firestore.js` | Firestore client | Needs a service-account key that is not in the repo |
| `backend/src/config/googleAuth.js` | Google OAuth client | Looks complete; needs environment variables |
| `backend/src/routes/auth.js` | Google sign-in, stores tokens | Works in outline; security problems below |
| `backend/src/routes/tasks.js` | Pulls data from all Google sources | No access control |
| `backend/src/routes/chat.js` | Chat endpoint | Cannot give a real answer |
| `backend/src/services/calendarService.js` | Next 20 calendar events | Looks complete, apart from token refresh |
| `backend/src/services/classroomService.js` | Classroom coursework | Wrong permission scope |
| `backend/src/services/gmailService.js` | Recent emails matching deadline keywords | Returns matching emails, not deadlines |
| `backend/src/services/aggregatorService.js` | Merges the three sources | The Gemini step is a comment |
| `backend/src/services/geminiService.js` | Gemini client | Broken import |
| `backend/src/services/otterAgentService.js` | Otter chat persona | Returns fixed strings |
| `backend/src/services/dbService.js` | Token storage | `saveUserTokens` is never called |

There is no frontend, README, `.env.example`, test or CI configuration. `axios` is a declared dependency that nothing imports.

## Defects

### Security

1. **Anyone who can reach the server can read a user's Google data.** `tasks.js:8` and `chat.js:9` trust a `userId` from the request body, and that ID is just the user's email address. `/api/tasks/sync` can then return calendar entries, coursework and email snippets. CORS allows every origin (`server.js:19`), and `app.listen(PORT)` is not limited to this computer (`server.js:33`). *(by reading)*
2. **Google tokens, including refresh tokens, are stored without application-level encryption** (`auth.js:48-52`).
3. **Sign-in has no `state` check**, so a forged callback is not detected (`auth.js:17-21`).
4. **A personal email address is hardcoded as a fallback** (`auth.js:45`). If Google returns no email, another person's tokens would be saved under that account. The address is also in Git history.

A pattern search of the full history found no committed API keys or private keys.

### Functional

5. **Gemini can never start.** `geminiService.js:1` imports `GoogleGenAI` from `@google/generative-ai`. The locked version, 0.24.1, exports `GoogleGenerativeAI` and has no `GoogleGenAI`; this was checked against the published package. The error is caught, so the model is always `undefined`.
6. **Chat would still be fake if Gemini worked.** `otterAgentService.js:31` returns a fixed sentence and never calls the model.
7. **Chat always loses the user's deadlines.** Without Gemini, the aggregator returns `raw` (`aggregatorService.js:28`), but chat only reads `data` (`chat.js:23`). The reply therefore always reports 0 records.
8. **Classroom coursework will be refused.** Google requires a `classroom.coursework.*` scope for this call. The app asks only for `courses.readonly` and `student-submissions.me.readonly` (`auth.js:11-13`). The failure is swallowed, so it looks like "no assignments".
9. **Google access will probably stop when the access token expires.** The three services create an OAuth client without the client ID and secret needed to refresh it (for example `calendarService.js:9`). *(by reading)*
10. **Source failures are hidden.** `aggregatorService.js:14-16` turns every error into an empty list, so a failure and "nothing due" look the same.

## What to keep

| Item | Decision | Reason |
|---|---|---|
| Remy's name and supportive otter persona | **Keep** | Rewrite as Remy's local system prompt; the current one is an academic assistant called "Otter" |
| Failing sources do not break the others | **Keep the idea** | Apply it to the desktop modules, but report the failure |
| Calendar, Classroom and Gmail readers | **Park** | Potentially useful as an opt-in feature later; not in the desktop spec |
| Express, Firestore, Gemini, Google OAuth, CORS | **Do not use** | The spec asks for local-first operation with no Google account |

**Proposal:** leave `backend/` in place and unmodified, and do not connect it to the desktop app. Nothing is removed silently. Do not deploy it before defects 1-4 are fixed.

## The `/pet` skill

No `/pet` skill is available in Claude Code on this machine. The match is a Codex plugin, `work-pets` 0.1.10, with three skills: `pets`, `create-pet` and `update-pet`. All three were read, together with the animation-row reference and most of the sprite-sheet contract.

| What the skill says | Effect on Remy |
|---|---|
| It is for ChatGPT pets. It excludes "other-app pets" and says to clarify before invoking. | You confirmed this use on 2026-12-29 |
| All art must come from the `image_gen` tool. Code-drawn substitutes are forbidden. | That tool is not available in this session, so the art must be made in Codex or ChatGPT |
| It outputs one 1536x2288 transparent sheet: 192x208 cells, 9 animation rows and 16 look directions | A good base format; Remy's engine will load it |
| It covers idle, run right, run left, wave, jump, failed, waiting, working and review | Sleep, thinking, climbing, grooming and others need extra sheets |
| Its preparation and assembly scripts have those rows hardcoded | Extra sheets need their own prompts and validation |
| Its licence is "Proprietary" | Do not copy its scripts into this repository |

It contains art instructions only. It has nothing on desktop windows, movement or behaviour.

## Missing inputs

1. **The thinking-pose illustration.** The main otter reference arrived on 2026-12-29 and is saved in `art/reference/`. It has no thinking pose, which the spec mentions separately.
2. **Sound effects.** None exist. They need to be made or licensed.
