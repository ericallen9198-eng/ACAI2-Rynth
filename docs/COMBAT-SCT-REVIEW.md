# Empyrean Gold SCT review and native port

The uploaded `RynthSct_EmpyreanGold.zip` is useful visual source material, but **it
is not an installable native Rynth plugin as supplied**. The v0.1.12 Combat package
incorporates its theme and adapted motion/effects into the existing native app.

## Original ZIP findings

| Finding | Evidence and consequence |
|---|---|
| Native loader incompatibility | `RynthSctPlugin.csproj:4` targets `net48`; `RynthSctPlugin.cs:19` derives from Decal `PluginBase`. There are no genuine Rynth SDK/PluginCore references, lifecycle exports or embedded plugin manifest. Public methods named `OnExternalChatMessage` do not register themselves with Rynth. |
| Source only | The ZIP contains C# and JSON, no compiled plugin/dependency DLLs. An unmodified build with no installed Decal reference fails with missing Decal/base/event types. Installing Decal would still not supply the native Rynth adapter. |
| Rendering disabled | `HAS_IMGUI` and its package are commented out; the renderer's drawing bodies compile empty. Enabling the suggested old binding would not automatically match the engine's current binding. |
| Incomplete viewport/font integration | The viewport defaults to 1920×1080 and is never updated by the supplied entry point. Cinzel is named but no font asset/atlas integration is supplied. Several font and gradient parameters were unused by its renderer. |
| Incorrect/incomplete combat parsing | Controlled tests miss `Critical hit! You bash ...`, comma-formatted damage, incoming `scratches your chest`, and `You evaded ...`. A fire bolt is classified as melee. A quoted allegiance line containing `blocked` falsely becomes EVADE. Stamina restoration is labeled MANA; another person's restoration can be presented as a self-heal. |
| Resource/lifecycle gaps | Text and particle lists have explicit caps, but bolts/flashes/rings/reticles only expire during updates and lack burst caps. Theme sections and numeric values are not validated. Missing JSON produces an empty event dictionary and silent blank output. Repeated errors append to an uncapped log. Direct callback/render mutation is not an appropriate native Rynth queue boundary. |

The uploaded files remain unchanged in the review workspace. Its unmodified build
and parser checks were run separately. No game client or provider calls were used.

## What the native version keeps

- The supplied JSON preset, colors, event scales, prefixes/suffixes and sublabels.
- Fountain, vertical, sideways, pop-and-hold and spiral motion; pop/impact entries.
- Text outlines, spacing, italic geometry, hot-core and linear color gradients.
- Elemental trails, shard/ember/wisp motion, lightning arcs, impact flashes/rings
  and decorative hit markers. Optional text-layer shake defaults off.

The native hot-core renderer splits glyph geometry at the bright center; merely
coloring a glyph quad's four corners would lose that center. Shadows and blooms
are bounded drawing approximations. Fonts use Rynth's existing atlas; Cinzel and
per-event custom font registration are not implemented. The unused imported mana
style remains data; the old speculative vital parser is not imported.

## What replaces the original wiring

The existing API-92 managed x86/.NET 10 Combat adapter owns native observation,
queueing, lifecycle and the toolbar. The existing native parser supplies typed
float events. Theme code only reads their presentation data; damage, source,
healing and special-notice accounting remain with Combat. Resist/sneak labels do
not inherit the original template's misleading EVADE/CLEAVE text.

The float stream holds at most 48 entries for five seconds. Motion/particles are
sampled from deterministic event identity and age rather than retained simulation
objects. Effects have a maximum of 40 particle candidates per event and 320 drawn
particles and 32,000 theme vertices per frame. Older/quiet effects yield when the
presentation budget is full; accounting does not drop. No theme files are polled each frame. JSON reads are capped
at 64 KiB with 16 custom files; schemas, required sections, colors and numeric
ranges are checked before rendering. Bad reloads retain previous valid themes.

## Verification and limits

Controlled Core tests cover preference migration, exact supplied theme loading,
five deterministic motion paths, healing/lane separation, expiration, particle
budgets, malformed/oversized JSON, hot reload and unchanged accounting. The
Windows release workflow also runs the real matching ImGui bindings in an isolated
synthetic process to check native drawing, finite vertices, a bright hot-core
center and peak geometry budgets, alongside the genuine toolbar export smoke.
Windows publishing embeds the actual SDK manifest. No fake SDK is used.

These checks establish build/loader-contract and synthetic rendering compatibility;
they are not a live game screenshot or an overnight client-memory test. Use the
built-in 30-second Preview effects after installing the complete package. Keep
engine versions and DLLs together and follow `COMBAT-SETUP.md`.
