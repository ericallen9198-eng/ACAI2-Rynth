# Keyfer Bridge v0.20.5 — friendly banter and game-safe text

Keyfer should treat casual guild chat as conversation. Friendly jokes, self-deprecation,
raid hype and obvious comic exaggeration are welcome without a disclaimer after every
joke. He should keep punchlines connected to the latest exchange.

The supplied “what are the odds of us defeating the Drift Curator?” question now takes
a narrow social route: one conversational answer, without wiki tools or automatic page
citations. Requests for actual odds, serious calculations, mechanics, strategy and drops
retain wiki eligibility and factual safeguards. Humor must not become invented observed
wins, mechanics, player traits or measured probabilities. Existing moderation, owner
exceptions, memory privacy and native command restrictions remain.

The <d83d><de04> in the supplied chat was a smiling emoji (U+1F604) rendered as UTF-16
surrogate markings. Replies now remove unsupported supplementary Unicode, emoji,
variation selectors, joiners and pasted surrogate tokens. Ordinary accented names and
existing punctuation normalization remain. An emoji-only answer becomes silence.
This deterministic text filtering applies to normalized conversation and treasure banter.
The prompt also requests plain text without emoji.

## Update

1. Stop the current Bridge with Ctrl+C; close its launcher window.
2. Extract the entire ZIP. Back up your active Bridge folder.
3. Copy the ZIP's Bridge folder over your existing ACTIVE Bridge folder and replace
   matching program files. Keep your Data, Knowledge, Config, keyfer.json, API key and
   custom environment settings. The package contains no replacement player data.
4. Launch with your existing launcher, or keep Start-Keyfer-Luna.cmd beside that
   Bridge folder and use it. Confirm the console says **ACAI2 Bridge v0.20.5**.
5. No client plugin reinstall or game restart is needed for this Bridge-only update.

Try a playful fight prediction, then a serious mechanics question. Verify normal chat
contains no emoji markings. Automated tests inspect prompts/routing and use fake HTTP;
they cannot prove a real model's sense of humor. Existing external behavior files are
preserved and may also influence tone. No live provider requests are made in tests.
