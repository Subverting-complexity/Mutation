# Dictation: turning speech into text

Dictation is the feature most people end up using every day. You press a shortcut,
talk, press it again, and a second or two later your words are sitting there as
text — ready to paste into an email, a chat message, or a document.

## The basic loop

1. Press **Shift+Alt+U**. Mutation plays a short beep and starts recording.
2. Say what you want to write. Take your time — pauses are fine.
3. Press **Shift+Alt+U** again. The beep tells you recording has stopped.
4. A moment later — usually one to three seconds for a few sentences — the text
   appears, and a success beep plays.

That's it. The shortcut is global, so it works no matter which app you are in. You
never have to switch to Mutation first.

If you prefer clicking, the **Speech to Text** card on the main window has a
**Record** button that does exactly the same thing.

> **Shift+Alt+U** is just the default. Every shortcut in Mutation can be changed.
> Open **Settings** with **Ctrl+Comma** and look on the **Hotkeys** tab.

## Holding a shortcut instead of pressing twice

If you would rather not press twice, hold a shortcut down while you talk, like the
button on a walkie-talkie.

1. Press and hold **Alt+E**. You hear the usual start beep, and recording begins.
2. Keep holding while you speak.
3. Let go. The recording stops, and your text arrives just as it does after
   **Shift+Alt+U**.

**Alt+U** works the same way, and then runs your **Auto-Run** AI prompt on the text,
just like **Shift+Alt+I**.

Recording stops only when every key of the shortcut is up. So if you let go of E but
still have your thumb on Alt, Mutation keeps recording. It stops when Alt comes up
too.

A few things are worth knowing:

- **It waits a moment after you let go.** Recording carries on for a short
  **release delay** (0.3 seconds to start with), so your last word is not cut off.
  Press the shortcut again within that moment and the same recording simply carries
  on.
- **A quick tap is ignored.** If you hold the shortcut for less than the **minimum
  hold time** (half a second to start with), Mutation treats it as an accident. You
  hear the failure beep and "Too short to record. Hold the shortcut down while you
  speak." Nothing is sent off to be turned into text.
- **Letting go while it waits for the microphone cancels.** If the microphone is not
  ready yet (see below) and you let go before it is, nothing is recorded. You hear the
  failure beep and "Recording cancelled. You let go before the microphone was ready."
- **Pressing it while Mutation is busy cancels, as the toggle does.** Hold the shortcut
  while Mutation is still turning your last recording into text, or while the AI is
  tidying it up, and that work stops, exactly as if you had pressed **Shift+Alt+U**.
  Nothing new starts.
- **The two kinds of shortcut stop each other.** Hold **Alt+E** while a
  **Shift+Alt+U** recording is running, and that recording stops. Press
  **Shift+Alt+U** during a hold, and the hold recording stops.
- **A locked PC counts as letting go.** If you lock the PC with **Win+L** while
  holding the keys, Mutation cannot tell whether they are still down, so it stops
  recording.

You can change both timings, and both shortcuts, on the **Hotkeys** page in
**Settings**. Clear a shortcut's box if you do not want it at all.

## When the microphone is not ready yet

Some microphones take a second or two to open — a Bluetooth headset, or a USB mic
you have only just switched to. The same is true in the first moment after Mutation
starts, while it is still finding out what microphones the PC has. If you press the
dictation shortcut in that gap, Mutation holds your press rather than recording from
the microphone you have just left.

You hear a low two-tone sound that falls, and you see "Waiting for the microphone
to be ready — recording will start in a moment." As soon as the microphone opens,
the usual start beep plays and recording begins.

The low falling sound is worth learning, because it is the opposite of the two-tone
sound that rises when something has succeeded. Falling means "not yet".

Pressing the shortcut again while you are waiting does not start a second recording.
Mutation just says "Still waiting for the microphone."

If the microphone still has not opened after eight seconds, Mutation stops waiting.
What happens then depends on whether it has a working microphone to fall back on:

- **There is one.** You get the failure beep and "The microphone you chose is still
  not ready. Recording from ... instead." The recording goes ahead on the named
  microphone, so you are never left unable to dictate.
- **There is not.** You get the failure beep and "The microphone is still not ready,
  so nothing was recorded." Press the shortcut again to try once more.

If that keeps happening, restart Mutation. A microphone whose driver has stopped
answering does not let go until the app is restarted, so picking a different one in
the dropdown will not help.

Stopping a recording never waits. Once you are recording, the microphone is already
open, and your press to stop takes effect straight away.

If you are holding **Alt+E** or **Alt+U** and let go while Mutation is still waiting,
the wait is cancelled and nothing is recorded.

## Changed your mind while it is transcribing

While Mutation is turning your recording into text, the **Raw Transcript** box
reads "Transcribing..." and the buttons are greyed out. Press **Shift+Alt+U** once
more and it gives up on that recording.

You hear two things, a second or so apart. First the failure beep and "Cancelling
transcription..." — that is Mutation telling you your keypress arrived. Then, once the
transcription has actually let go, "Transcription cancelled." The box empties itself
and everything is yours to use again.

If you press again in between, you hear "Already stopping." Nothing has gone wrong —
your first press landed, and Mutation is waiting for the transcription service to let
go of the request.

Your recording is not lost. It is still the session Mutation has selected, so you
can press **Retry transcription** to send it off again — or step back to it later
with the **older** and **newer** arrow buttons.

## Recording and cleaning up in one step

There is a second shortcut, **Shift+Alt+I** by default, that records *and* then
runs your chosen AI prompt on the result — all from the one press. So you can
ramble a bit, and what comes back is already tidied into proper sentences.

On the main window this is the **Record and Format** button, next to **Record**.

Which prompt runs is up to you: it's the one you have marked as **Auto-Run**. See
[Using AI prompts on your text](ai-prompts.md) for how to set that up.

## Changed your mind while the AI is tidying up

The AI step happens after the transcription, and it can take a lot longer. If the
service is down, Mutation keeps trying — giving each attempt a longer window than the
last — for about **ten minutes** before it gives up. So this is the wait you are most
likely to want out of.

While it runs, the **Raw Transcript** box reads "Processing with LLM..." — LLM is just
the app's short name for the AI. Both **Record** and **Record and Format** stay
available, renamed to **Stop LLM processing**. Press either button, or press
**Shift+Alt+I** or **Shift+Alt+U** again. Any of those gives up on the AI step.

You hear the failure beep and "Cancelling LLM processing..." Then, once the request has
let go, the success beep and "LLM processing cancelled. Transcript ready." Press again
while it is still winding down and you hear "Already stopping." — the first press
did register; the AI is just taking a moment to let go.

Your dictation is not thrown away with it. Everything you said is still transcribed,
still in both boxes, and still on your clipboard — just without the AI's tidying up.
Cancelling costs you the polish, never the words.

## Where the text ends up

Once a recording is transcribed, the text lands in three places at once:

- The **Raw Transcript** box on the main window — exactly what the transcription
  service heard.
- The **Formatted Transcript** box, just below it — the same text after your
  find-and-replace rules have been applied. If you haven't set any rules up, the
  two boxes will look the same. See
  [Automatic find-and-replace rules](transcript-formatting.md).
- Your **clipboard**. The formatted version is copied automatically, so you can
  paste it anywhere with **Ctrl+V**.

Both boxes are ordinary text boxes. You can read them with your screen reader,
edit them, or select and copy from them.

## Getting the text into the app you were using

This is the part that trips people up, so it's worth reading slowly.

On the **Automation** card there is a dropdown called **Third-party interaction**.
It decides what Mutation does with your transcript *after* it has copied it to the
clipboard. There are three choices:

| Choice in the list | What happens |
|---|---|
| **Paste into 3rd party application** | Mutation copies the text and then presses **Ctrl+V** for you, so it appears in whatever app was in front. |
| **Send keys to 3rd party application** | Mutation types the text out, one keystroke at a time, as if you had typed it yourself. |
| **Don't insert into 3rd party application** | Mutation does nothing further. The text stays in the Mutation window and on the clipboard, and you paste it yourself. |

> A line of explanation appears underneath the dropdown as soon as you pick one, and
> your screen reader reads it out.

**Which should you pick?**

Start with **Paste into 3rd party application**. It is the fastest and it handles
long text without trouble.

Switch to **Send keys to 3rd party application** when an app refuses to accept a
paste, or mangles it. Some older apps, some remote-desktop sessions, and some web
forms behave that way. Typing is slower and you will see the letters appear one by
one, but it works almost everywhere.

Choose **Don't insert into 3rd party application** when you want to look at the text
before it goes anywhere — or when you are dictating notes into Mutation itself and
don't want stray text landing in another window.

One thing worth knowing: if the Mutation window itself is the one in front, nothing
is inserted anywhere. Mutation won't paste into itself.

Whichever choice you make, Mutation waits for the typing or pasting to finish before
it tells you the result. It checks twice that the text can land: once before sending,
by comparing how much privilege the app in front is running with against its own, and
once after, that Windows accepted the keystrokes. Either check failing gets you the
failure beep and a message saying the text could not be sent, instead of a success beep
for text that never landed. The transcript stays in the Mutation window either way, so
nothing is lost.

The check before sending is the one that catches an app running as administrator.
Windows throws keystrokes aimed at those away without telling the sender, so asking
first is the only way to know — see
[Troubleshooting](troubleshooting.md) for what to do about it.

Neither check is a cast-iron guarantee. If Windows will not tell Mutation anything
about the app in front, Mutation sends the text rather than refusing to. So if a
success beep is ever followed by an empty window in the other app, the text is still
in Mutation — paste it yourself with **Ctrl+V**.

### Sending a shortcut afterwards

In **Settings**, on the **Speech to Text** page, there is an optional box called
**Send hotkey after transcription**. Whatever shortcut you put there is sent to the
active app once the transcript has been delivered.

It exists for apps that need one extra keypress to finish the job — for example
sending **Ctrl+V** to paste, or a **Tab** or **Enter** to move on. Leave it blank
if you don't need it.

If the transcript could not be delivered — you hear the failure beep — the shortcut is
not sent. It usually acts on the text, and sending it when nothing arrived would aim it
at whatever was there before.

It is sent after every way of finishing a transcript: dictating, running a prompt over
one, and the **Format transcript** button.

Write the shortcut the ordinary way, like **Ctrl+V** or **Ctrl+Shift+Delete**. You can
list more than one, separated by commas, and they are sent in turn.

## Choosing a transcription service

At the top of the **Speech to Text** card is a dropdown listing your transcription
services.

A transcription service is simply an online service that receives your recording,
listens to it, and sends the text back. Mutation doesn't do the listening itself —
it hands the audio over and waits for the answer. Different services differ in how
fast they are, how accurate they are, and what they charge, so it's worth trying a
couple and settling on the one you like.

Out of the box, Mutation knows about:

- **OpenAI gpt-4o-transcribe** (and its smaller, cheaper sibling
  gpt-4o-mini-transcribe)
- **Groq Whisper 3**
- **Deepgram Nova3**
- **Microsoft MAI-Transcribe-2.5** (and the older MAI-Transcribe-2), through your own
  Azure Speech resource. See
  [Setting up Microsoft dictation](#setting-up-microsoft-dictation) for how to get one.
- Any other service that speaks the same language as OpenAI's Whisper

Each service needs an API key — a long password that lets Mutation talk to the
service on your behalf. See [Getting started](getting-started.md) for where those go.

> Switching which service is *active* takes effect straight away — just pick a
> different one from the dropdown. If you **add**, **remove**, or **edit** a
> service definition in Settings, the change applies as soon as you press **Save**.

## Setting up Microsoft dictation

Microsoft's MAI-Transcribe service does not hand you a key straight away. First you
create your own Azure Speech resource: a small piece of Microsoft's online service that
belongs to you. Mutation then sends your recordings to it. Microsoft calls this "a
Microsoft Foundry resource for Speech". You only set it up once.

Before you start, you need two things:

- **An Azure account with a subscription.** Azure is Microsoft's online service, and the
  subscription is the account that Microsoft charges. If you do not have an account yet,
  the [Azure portal](https://portal.azure.com) offers to create one when you go there.
- **Permission to create things in that subscription.** You need to be an **Owner** or a
  **Contributor** on it. If someone else looks after Azure where you work, ask them.

Microsoft charges for MAI-Transcribe by the hour of audio it transcribes. Look at
Microsoft's Azure Speech pricing page for today's price. Microsoft does not say whether
its free pricing tier works with MAI-Transcribe, so do not count on it.

### Step 1: create the resource in Azure

The Azure portal is the website where you look after your Azure resources. The steps
below use the words the portal showed when this guide was written. If Microsoft changes
the portal, some labels may be slightly different.

1. Go to the [Azure portal](https://portal.azure.com) and sign in.
2. Open the
   [form that creates a Foundry resource](https://portal.azure.com/#create/Microsoft.CognitiveServicesAIFoundry).
   You can also find it in the portal's list of services, under **Foundry**.
3. Fill in the form:
   - **Subscription**: the subscription that pays for it.
   - **Resource group**: a folder that keeps your Azure resources together. You can
     create a new one, for example called "Mutation".
   - **Region**: where in the world the resource lives. Pick the one nearest to you
     from this list, because MAI-Transcribe is only offered in these regions:
     Central India, Central US, East US, North Europe, Southeast Asia, Sweden Central,
     West Europe, West US and West US 2. A resource in any other region does not work
     for dictation.
   - **Name**: a name you will recognise later.
4. Select **Review + create**, check what it shows you, and then select **Create**.
5. Wait until Azure says the resource is deployed (ready), and then select
   **Go to resource**.
6. In the resource's menu, under **Resource Management**, open **Keys and Endpoint**.
7. Copy a key from that page. Treat it like a password.
8. Copy the **Endpoint** too. It is the web address of your resource, and it looks like
   `https://yourresourcename.cognitiveservices.azure.com`.

### Step 2: tell Mutation about it

1. Press **Ctrl+Comma** to open **Settings**.
2. Choose **API keys** in the list on the left. Paste the key into
   **Microsoft (Azure Speech) API key**.
3. Choose **Speech to Text**. Under **Service definitions**, press **Add service**. A new
   service appears at the end of the list, called **OpenAI Whisper 1**, because every
   new service starts out set up for OpenAI.
4. Expand the new service. Change **Name** to something you will recognise, such as
   "Microsoft MAI-Transcribe". This is the name you pick on the main window later.
5. Set **Provider** to **Microsoft**. Mutation then empties the **Base domain** and
   **Model id** boxes if they still hold the OpenAI address and **whisper-1**.
6. Paste the endpoint into **Base domain**, in place of anything already there.
7. Make sure **Model id** is empty, to use MAI-Transcribe-2.5. Type
   **MAI-Transcribe-2** there only if you want the older model.
8. Make sure **API key override (optional)** is empty, and clear it if it holds another
   key. It is only for giving this one service a different key from the one on the
   **API keys** page.
9. Press **Save**. Your new service is in the main window's list straight away.
10. On the main window, in the **Speech to Text** card, pick your new service from the
    dropdown at the top. Dictate as usual with **Shift+Alt+U**.

Already have a service you want to switch to Microsoft? Create the resource in
**Step 1** if you have not already. Then, in **Step 2**, do numbers 1 and 2 so Mutation
has your key. Expand your existing service instead of adding a new one, and carry on
from number 5.

Microsoft normally hides swear words by turning them into asterisks (little stars).
Mutation asks Microsoft not to, so your text keeps swear words just as you said them.

If Microsoft dictation fails straight away, the message tells you what is wrong. See
[Microsoft dictation fails straight away](troubleshooting.md#microsoft-dictation-fails-straight-away)
for what each message means.

## The Prompt box

Under the session buttons there is a box simply labelled **Prompt**. It's optional
and easy to overlook, but it can noticeably improve your results.

Whatever you type here is sent along with each recording as a hint about what kind
of words to expect. It is especially good at getting unusual spellings right.

Say you work with a colleague called Siobhán, a product called Kestrel Nine, and
you keep saying "EBITDA". Type those into the Prompt box and the service will
spell them properly instead of guessing:

```
Siobhán, Kestrel Nine, EBITDA, Bloemfontein, Anthropic
```

A list like this suits every service. Deepgram and Microsoft take only the list: they
treat everything in the box as words to listen for, so keep sentences out of it when
you use one of them. There is more about this in [Settings](settings.md).

The Prompt box belongs to whichever service is currently selected, so you can keep
a different list of terms for each one. It saves itself as you type.

## Working with past recordings

Mutation keeps your recent recordings so you can go back to them.

- The **older** and **newer** arrow buttons step back and forward through your
  recent sessions.
- **Play selected session** plays the one you've landed on, so you can hear what
  you actually said. A long recording takes a moment to get ready before the sound
  starts; if it takes more than a blink, Mutation says "Decoding" and the name of
  the file, so you know it is working on it. The window stays usable throughout, and
  pressing the button again stops it — even while it is still getting ready.
- The **Speed** dropdown changes how fast it plays back, from half speed up to
  three times normal. Voices stay at their natural pitch at every speed — nobody
  turns into a chipmunk.
- **Retry transcription** sends the selected recording off to be transcribed again.
  This is the useful one: if a transcript came back wrong, pick a different service
  or add some terms to the Prompt box, then press Retry. A recording you made to
  [change settings by voice](voice-settings.md) is not pasted when you retry it:
  Mutation works out the settings change from it again instead.

By default Mutation keeps the last **10** recordings, and quietly deletes the
oldest ones beyond that. You can set this anywhere from 1 to 500 in **Settings**,
under **Recording sessions to keep**. A recording that is still in progress is
never deleted.

The recording you have selected is never one of the ones cleared away, nor is one
that is playing.

If the selected recording goes missing some other way — you deleted the file
yourself, say, or something else tidied the folder — **Play selected session** says
"Audio file not found", and names the recording it has selected for you instead. It
picks the newest one. That way the next button you press acts on a recording that is
really there, and you know which one it is. If there are no recordings left at all,
you just get "Audio file not found", because there is nothing to move to.

## Transcribing a file you already have

You don't have to record inside Mutation. If someone sends you a voice note, or you
have a recording of a meeting, use the **Upload audio for transcription** button on
the **Speech to Text** card. Pick the file and Mutation transcribes it the same way
it would a live recording.

It accepts audio files — MP3, WAV, M4A, AAC, FLAC, OGG, OPUS, WMA — and video
files — WEBM, MP4, AVI, MKV, MOV, WMV, M4V. With a video, Mutation pulls out the
soundtrack and transcribes that. Long files take longer, naturally; Mutation allows
a much more generous wait for them than for a quick live recording.

## Trimming the quiet bits

Mutation trims long silent gaps out of your audio before sending it off. This means
the pauses while you think don't make the recording bigger and slower than it needs
to be. It applies to recordings you make and to files you upload, and it is on by
default — leave it on unless you have a reason not to.

If you want to fine-tune how aggressive the trimming is, the dials live in
[The Settings window](settings.md).

---

## Where to next

- [Using AI prompts on your text](ai-prompts.md) — clean up, rewrite, or summarise
  what you dictated.
- [Automatic find-and-replace rules](transcript-formatting.md) — fix recurring
  mistakes automatically.
- [Keyboard shortcuts](keyboard-shortcuts.md) — the full list, and how to change
  them.
- [Muting your microphone](microphone.md) — choosing which microphone Mutation
  records from.
