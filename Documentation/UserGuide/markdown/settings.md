# The Settings window

Everything you can change about Mutation lives in one window. This chapter walks
through it, category by category, so you know where to look.

## Opening it and finding your way around

Press **Ctrl+Comma** while Mutation's window is in front. You can also open the
menu (**Alt**, then **H**) and choose **Settings**.

The window has two halves. Down the left is a list of categories. On the right are
the settings for whichever category you have picked. Move between categories with
the arrow keys; the heading above the right-hand side always tells you which one
you are in.

At the bottom are **Save** and **Cancel**. Nothing you change takes effect until
you press **Save**. Then it all applies straight away, so you never need to restart
Mutation. **Cancel** throws away everything you changed in that visit.
**Escape** closes the window too.

## The search box

Above the category list is a **Search settings** box. Type into it and two things
happen at once: the category list shrinks to the categories that match, and the
settings on the right hide any section that does not mention your word.

Non-matching sections are removed rather than greyed out, so they disappear from
the Tab order and from your screen reader as well as from the screen. A short line
under the search box tells you how many categories and sections matched, and it is
announced politely as you type — you never have to go hunting to find out whether
your search found anything.

Press **Escape** while you are in the search box to clear it and put everything
back.

## The Advanced switch

Bottom right there is an **Advanced** switch. It does one thing: turning it on
reveals an **Open Mutation.json** button, which opens the raw settings file in
whatever program your PC uses for that file type. Most people never need it.
Leaving Advanced off simply hides that button.

## The categories

### Audio

Your microphone and the little sounds Mutation makes.

| Setting | What it does |
|---|---|
| Microphone visualization | Shows a live waveform of the microphone input while recording. Turn it off to save a bit of CPU. |
| Toggle microphone mute | The shortcut that mutes and unmutes everything. |
| Use custom beeps | Play your own sound files instead of the built-in beeps for status cues. |
| Beep files | One file each for Success, Failure, Start, End, Mute and Unmute. **Browse...** picks a file, and the small play button lets you hear it. The low falling "waiting for the microphone" sound is built in and always plays as-is. |

Mutation keeps a connection to your speakers open for the whole time it is running, so
that a sound arrives the moment it is meant to. This is why the success sound now
follows your dictation straight away instead of turning up several seconds later. Two
things follow from it, and neither one needs anything from you:

- Windows lists Mutation in its volume mixer for as long as the app is open, even when
  it is not making a sound. You can set Mutation's own level there if the beeps are
  louder or quieter than you would like.
- Sounds that happen close together now play over each other instead of cutting each
  other off. If a slow transcription is beeping to say it is trying again, and the
  transcript arrives mid-count, you hear both.

If you use a Bluetooth headset, this also keeps it awake rather than letting it doze
between sounds.

### Screen capture & OCR

Reading text out of pictures. OCR just means "pulling the words out of an image".

| Setting | What it does |
|---|---|
| Azure Computer Vision API key | The long password that lets Mutation use the text-reading service on your behalf. |
| Endpoint | The web address of that service. Whoever gave you the key gives you this too. |
| Use free tier | Use the free OCR tier, which limits how many pages each document can contain. |
| Invert screenshot before OCR | Flips the image colours first, which helps a lot with light text on a dark background. |
| Max document size (MB) | Biggest file or page Mutation will send. Anything larger is skipped before upload, so you never accidentally send something huge. Set it to 0 for no limit. |
| Paste OCR text into the active app | On by default. Puts the recognised text straight into whatever you were working in. Turn it off and the text still reaches your clipboard and the **OCR result** box. |
| Send hotkey after OCR | Optional keystrokes sent to the app you are in once the text has been delivered — a screen reader command that reads it back, for example. It comes after the paste above. |
| Keep the pointer put for (milliseconds) | 1500 by default, and anything up to 10000. After a capture, Mutation watches the mouse pointer for this long and puts it back if something else moves it. Some magnifiers move the pointer to the flashing text cursor of whatever app comes back to the front. Your own hand always wins: move the mouse and Mutation guards the new spot instead, and a click or a scroll stops the watch at once. Set it to 0 to switch it off. |
| Wiggle the mouse pointer during a capture | Off by default. Shakes the pointer back and forth at both ends of a capture — when the overlay opens and again when it goes away — then leaves it exactly where it started. Only useful if your magnifier keeps losing the pointer — see [Screen capture and OCR](screen-capture-and-ocr.md) for what that looks like. |
| Wiggle every (milliseconds) | How long between one shake and the next. 50 by default, and anything from 10 to 500. |
| Keep wiggling for (milliseconds) | How long each shake lasts. 200 by default, and anything from 50 to 5000. It happens twice per capture, once at each end. You always get at least one shake, so setting this shorter than the interval above still gives you one. |
| Wiggle distance (pixels) | How far the pointer moves each time, out and straight back. 1 by default, and anything from 1 to 64. Raise it if your magnifier ignores the shake — some treat very small movements as an unsteady hand. The pointer always ends up exactly where it started. |

The timeout and the "how many at a time" numbers have sensible defaults and hover
help. Leave them alone unless something is timing out on you.

### Speech to Text

Where your dictation gets turned into text.

| Setting | What it does |
|---|---|
| Service definitions | The transcription services you can pick from. Each one has a name, a provider (OpenAI Whisper, Deepgram or Microsoft), an optional key of its own, a model, and a prompt. |
| Per-service prompt | Optional priming text sent with each transcription to nudge the spelling of names and the punctuation. |
| Recording sessions to keep | How many past recordings stay on disk. Once you pass this, the oldest go first; the recording in progress is never deleted. Anything from 1 to 500, and 10 by default. |
| Temp directory | The folder your recordings are written to while they are being made. It starts out as `%USERPROFILE%\Mutation`, which means a folder called Mutation inside your own user folder. You can type a full path that starts with a drive, like `D:\Recordings`, or one that starts with a Windows variable (a short code in percent signs that Windows swaps for a real folder), like `%USERPROFILE%` for your user folder or `%LOCALAPPDATA%`. A `~` at the start also means your user folder, so `~\Recordings` works too. |
| Send hotkey after transcription | Optional keystrokes sent to the app you are in once your text arrives, for example **Ctrl+V** to paste. |
| Strip silent gaps from audio | Removes long silences before the audio is sent, so pauses while you think do not bloat the recording. |
| Maximum upload size (MB) | The biggest audio file Mutation sends in one go. Anything larger is broken into pieces and sent one after the other. 24 by default. |

> Adding, removing, or editing a service definition applies as soon as you press
> **Save**. The per-service prompt and your choice of active service apply straight
> away. You choose which service is active from the main window.

If the service you are using is Deepgram or Microsoft, the prompt is simply a list of
words you want it to listen out for. Type them separated by commas, like this:

```
Adrienne, Kobus, Mutation
```

You can also put each word, or a few, on a line of their own. Full stops inside a name,
such as `Dr. Bosch`, are safe. A full stop at the end of a line is optional and is not
treated as part of the last word.

These two services do not read sentences. Everything in the box is treated as the list,
so remove any sentences you have left there, or they are sent as words to listen for.
Deepgram and Microsoft limit how many words they accept, so a long block of text may be
refused.

The older way still works: a line that starts with `keyterms:`, such as
`keyterms: Dr. Bosch, Mutation, WinUI`. When the box has a line like that, only that line
is used. Each time Mutation starts, it rewrites such a prompt on a Deepgram or Microsoft
service as a plain list of the same words, and drops any other text in it, because those
services never used that text.

When you change a service's provider to Deepgram or Microsoft, Mutation empties the
prompt if it still holds the starting OpenAI prompt ("Hello, let's use punctuation.
Names: Kobus, Piro."). A prompt you wrote yourself is kept.

A Microsoft service needs two things filled in that the others can leave alone:

- **Base domain** is the endpoint of your own Azure Speech resource, such as
  `https://myresource.cognitiveservices.azure.com`. When you change a service's
  provider to Microsoft, Mutation empties this box if it still holds the OpenAI
  address. If the box is empty, or does not start with `https://`, Microsoft dictation
  stops with a message asking for the endpoint. Your key is not sent anywhere.
  [Setting up Microsoft dictation](dictation.md#setting-up-microsoft-dictation) shows where to find
  the endpoint.
- **Model id** can stay blank, which picks **MAI-Transcribe-2.5**. When you change a
  service's provider to Microsoft, Mutation empties this box if it still says
  **whisper-1**. You can type **MAI-Transcribe-2** instead to use the older model.

If you change a service back to OpenAI, Mutation fills an empty **Base domain** or
**Model id** box with the OpenAI address and **whisper-1** again.

Microsoft works out which language you are speaking by itself, so there is nothing to
set for that.

If you clear the **Temp directory** box, type a folder name on its own like
`Recordings`, misspell a variable like `%USERPROFILES%`, or type a character Windows does not allow in a folder name, such as `|`, Mutation cannot save yet. It puts its own folder back in the box, plays
the failure beep, and tells you what it did. Press **Save** again to accept that
folder, or type a full path of your own. The **Browse...** button next to the box
always gives you a full path.

The three silence numbers underneath (minimum silence, threshold, edge guard) fine
tune that trimming. The defaults are good; each has hover help if you want to
experiment.

Under **Large recordings** is **Maximum upload size (MB)**. Transcription services
refuse anything over about 25 MB in one request, which a long meeting recording will
sail past. When a recording is bigger than the number in this box, Mutation splits it
into pieces, sends them one after the other, and joins the results back together in
order, so you still get one transcript. It picks the splitting points where a long
pause was taken out, so a break falls between sentences rather than in the middle of
a word.

24 is the default and suits OpenAI. Set it to 0 if you never want a recording split,
for example with a service that accepts larger uploads. Otherwise the box takes
anything from 1 to 1000. If you type something smaller than 1, Mutation puts 1 back
in the box, because a piece any smaller than that is no use to a transcription
service.

### API keys

Your keys in one place. An API key is a long password that lets Mutation talk to a
service on your behalf.

| Setting | What it does |
|---|---|
| OpenAI API key | Used for OpenAI's AI models and for OpenAI/Whisper dictation. |
| Anthropic API key | Used for Anthropic (Claude) AI models. |
| Deepgram API key | Used for Deepgram dictation. |
| Microsoft (Azure Speech) API key | Used for Microsoft MAI-Transcribe dictation. The matching endpoint goes in the speech service's **Base domain** box. |

A speech service can override its key from the Speech to Text section. Otherwise
the key here is the one used.

### AI assistance

The AI models Mutation can send your text to.

| Setting | What it does |
|---|---|
| Request timeout (seconds) | How long to wait for the model to answer before giving up. |
| Retries | How many times to try again after a failed request. Retries help the very first request after a reboot succeed while the network warms up. Three by default. |
| Voice settings command model | The AI model used when you change settings by voice with **Alt+A**. Starts on the default model. If the model you pick is later deleted or renamed, the default model is used. See [Changing settings by voice](voice-settings.md). |
| Models | Your list of models. Each row has a name, a provider, an optional temperature, and a **Reasoning levels** button. Temperature controls how random the answers are. Leave it empty to use the provider's own setting. |

Capital letters in a model name do not matter, so `GPT-4.1` and `gpt-4.1` are the same
model. Each name may only appear once in the list, though — if two rows have the same
name, Mutation tells you which one is duplicated instead of quietly picking one.

Your prompts themselves are edited on the main window, not here.

#### Reasoning levels

Some AI models can think a problem through before they answer. A reasoning level says
how hard they think. A higher level can give a better answer, but it is slower and
costs more.

Each model row has a button that shows which levels you ticked, for example
**Reasoning levels: Low to Max**, **Reasoning levels: Off, Low, High**, or
**Reasoning levels: none**. A screen reader also reads the model's name with it.

To change them:

1. Press the button. A small window opens with a check box for each level, from
   lightest to heaviest. Focus starts on the first check box.
2. Tick the levels this model accepts. Press **Space** to tick or untick a check box.
3. Press **OK** to keep your changes. **Enter** on a check box does the same.
   Press **Cancel** or **Esc** to leave the levels as they were.

Focus then goes back to the button, and its text shows your new choice.

The levels depend on the provider:

| Provider | Levels, lightest first |
|---|---|
| OpenAI | None, Minimal, Low, Medium, High, Extra high |
| Anthropic | Off, Low, Medium, High, Extra high, Max |

**Off** and **None** ask the model not to think first. If you change a model's
provider, the button shows the new provider's levels.

Some newer Anthropic models cannot stop thinking completely. For those, **Off** asks
for the least thinking the model allows, so the prompt still runs first time:

- **claude-sonnet-5-5** gets its own "think only between steps" setting.
- **claude-opus-5-5**, the **claude-fable-5** models and the **claude-mythos-5**
  models think at the **Low** level.

Every other Anthropic model turns thinking off.

Each prompt asks for one level. If the model has that level ticked, the prompt uses
it. If not, the prompt uses the lightest level you ticked other than Off or None. If
only **Off** or **None** is ticked, the prompt uses that. If nothing is ticked,
Mutation sends no level, and the model does what it does by default.

The models Mutation comes with have every level ticked. A model you add yourself
starts with every level ticked too. If you change its provider before you change its
levels, it gets every level of the new provider.

**Temperature and reasoning.** While a prompt runs at a level other than Off or None,
Mutation does not send the model's temperature. The providers do not accept a
temperature while the model is thinking. **Off** on the models in the list above
does not send it either, because those models do not accept one.
If a model refuses the level and Mutation runs the prompt again without one, that
second try does not send the temperature either. Some models may not accept a
temperature then, and the second try must not fail because of it.

### Text to Speech

How Mutation reads text out loud. Voice, rate and volume live on the main window;
this page holds everything else.

| Setting | What it does |
|---|---|
| Enable speech preprocessing | Tidies text up before it is spoken — expanding abbreviations, dropping stray symbols. This is the master switch for all the clean-ups. |
| Individual cleanup rules | Seven switches you can flick on and off one at a time: remove code blocks, strip bold and italic symbols, strip heading marks, shorten web links, strip bullet markers, expand abbreviations, and normalise whitespace. They only apply while the master switch is on. |
| Rewind on resume (words) | When you carry on after a pause, rewind this many words so you regain your place. Set it to 0 for no rewind. |
| Rewind on resume after (seconds) | Only rewind if the pause lasted longer than this. A quick pause carries on from the exact word. |
| Announce progress every (percent) | How often your progress is spoken while reading something long. 25 means at 25%, 50% and 75%. |

The skip-back grace window and the two "only announce above this many minutes"
numbers have sensible defaults and hover help.

### Transcript formatting

Your own find-and-replace rules, applied to a transcript when you press **Format**.
Rules run from top to bottom, so the order matters — use the up and down arrows to
move them.

| Setting | What it does |
|---|---|
| Find / Replace with | The text to look for, and what to put in its place. |
| Match type | How Find is read. **Plain** replaces the literal text. **RegEx** treats it as a search pattern. **Smart** matches the word with the surrounding spaces and punctuation tidied up, which is the friendly choice for replacing a spoken word or phrase. |
| Case sensitive | When on, capitals must match exactly. When off, case is ignored. |

See [Automatic find-and-replace rules](transcript-formatting.md) for the full story.

### Interface

Small comforts for the main window.

| Setting | What it does |
|---|---|
| Max text-box visible lines | Caps how tall the transcript and OCR boxes grow on the main window. |
| Dictation insert preference | How your text reaches the app you are in. **Paste into 3rd party application** puts it in via the clipboard, **Send keys to 3rd party application** types it out one key at a time, and **Don't insert into 3rd party application** leaves the text in Mutation only. |
| Reset window position | Puts Mutation's window back to its starting position and size. Handy if it has ended up off-screen. |

### Hotkeys

Every keyboard shortcut in one place, plus the shortcut router. This one has a
chapter of its own: [Keyboard shortcuts](keyboard-shortcuts.md).

Two of the shortcuts record only while you hold them down, and a **Hold to dictate**
section under the list fine-tunes them. Any of the four can be changed, and the
change works as soon as you save.

| Setting | What it does |
|---|---|
| Hold to dictate | Records while you hold the keys down, and turns it into text when you let go. **Alt+E** to start with. Clear it to turn it off. |
| Hold to dictate and run the AI prompt | The same, then runs your **Auto-Run** AI prompt on the text. **Alt+U** to start with. Clear it to turn it off. |
| Release delay (milliseconds) | How long recording carries on after you let go, so your last word is not cut off. 300 to start with (a third of a second). Set 0 to stop the moment you let go. Pressing the shortcut again within this time carries on with the same recording. |
| Minimum hold time (milliseconds) | A hold shorter than this is treated as an accidental tap: nothing is turned into text, and you hear the failure beep. 500 to start with (half a second). Set 0 to keep every hold. |

The **Voice settings command (main window only)** row is also on this page. It is
**Alt+A** to start with, and it works only while the main window is in front. See
[Changing settings by voice](voice-settings.md).

### Timers

Reminders that play a sound every so often. **Add timer** adds one. Each timer has a
**Name**, an on/off switch, **Hours** and **Minutes** for how often it plays, a **Sound
file** with **Play** and **Browse...** buttons, and **Move up**, **Move down** and
**Remove**. This one has a chapter of its own too: [Timers](timers.md).

## The reset buttons

Next to most settings sits a small circular-arrow button. Your screen reader calls
it "Reset to default", and hovering shows the same thing — on the Hotkeys page it
even names the value, like "Reset to default (ALT+Q)".

Each button resets **only the setting it sits beside**. There is no button that
wipes the whole page or the whole app back to factory settings. If you want to
undo a whole visit, press **Cancel** instead of **Save**.

## Saving, and when saving goes wrong

Nothing is written down until you press **Save**. That is the moment your changes
reach the running app and get written to disk.

If the save fails — the file is locked, the disk is full, something like that —
Mutation tells you rather than failing quietly. A red bar appears at the bottom of
the Settings window titled **Save failed**, with the actual reason, followed by:
"Your changes were not saved. Fix the problem and press Save again, or press Cancel
to discard the changes." You also hear the failure beep, and screen readers get an
urgent announcement. Your changes are still sitting there in the window, so you can
fix the problem and press Save again.

The same treatment applies if the **Open Mutation.json** button cannot open the
file: a bar titled "Could not open settings file", with the reason.

## Where your settings live

Everything is kept in a single file called **Mutation.json**, in the folder
Mutation itself is installed in. Turn on the **Advanced** switch and press **Open
Mutation.json** to see it.

Two things worth knowing:

- **Back it up.** Copy that one file somewhere safe and you have your shortcuts,
  prompts, formatting rules and preferences saved. Dropping it back in place
  restores the lot.
- **Do not share it.** Your API keys are in there in plain text. Anyone who has the
  file can spend money on your accounts. Never email it, paste it into a chat, or
  attach it to a support ticket without stripping the keys out first.

## One last thing

You do not have to memorise any of this. Nearly every setting in the window has a
small help icon beside it, and hovering over it — or landing on the setting with a
screen reader — gives you the same plain explanation you have just read here.

## Where to next

- [Keyboard shortcuts](keyboard-shortcuts.md) — the Hotkeys page in full, including the shortcut router.
- [Getting started](getting-started.md) — the handful of settings worth filling in first.
- [A tour of the main window](main-window.md) — the settings that live on the main screen instead.
- [Troubleshooting](troubleshooting.md) — when something is not behaving.
