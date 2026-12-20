# Changing settings by voice

Instead of opening Settings and hunting for the right page, you can just say what you want. For example, "change my speech service to Deepgram and make the reading rate faster". Mutation works out which settings that means, shows you the changes, and changes nothing until you say yes.

## How to use it

1. Switch to Mutation's main window, for example with **Alt+Tab**.
2. Hold down **Alt+A**.
3. You hear the start beep. Say what you want to change.
4. Let go of the keys. You hear the stop beep.

The status line says "Working out the settings change you asked for..." while Mutation thinks it over. It stays there until the window of changes opens. This can take a while, so if it takes longer than 4 seconds, you hear a soft tick every 4 seconds. That tells you Mutation is still working.

When the window of changes opens, you hear a short tone. Nothing has been changed yet. If Windows opens the window behind another app, the status line says "Your voice settings changes are ready. Switch to Mutation to review them." Press **Alt+Tab**, or click Mutation on the taskbar, to go to it.

## Changing your mind while Mutation works

While the status line says "Working out the settings change you asked for...", you can stop. Press **Escape** in the main window, or press **Alt+A** again. Mutation stops, and says "Cancelled. Nothing was changed." The window of changes does not open, and none of your settings change.

## Where it works

**Alt+A** works only while the main window is in front. It does nothing in other apps or in the prompt editor. If you hold it while the Settings window or another Mutation dialog is open, you hear the failure beep, and Mutation says "Close the dialog first, then try again." Close the dialog, then hold **Alt+A** again.

There is one exception. When you are recording a new shortcut on the **Hotkeys** page in Settings, pressing **Alt+A** records it as the new shortcut, as usual.

You can change the shortcut, or turn it off, on the **Hotkeys** page in Settings. See [Keyboard shortcuts](keyboard-shortcuts.md).

You can also find this feature in the menu. Open the menu with **Alt**, then **H**, and choose **Change settings by voice**. The item shows your own shortcut, for example **Change settings by voice (hold Alt+A)**. If you turned the shortcut off, it says **Change settings by voice (shortcut turned off)**. Choosing it opens this chapter in your browser.

## What the recording does

It records like the hold to dictate shortcuts: the same beeps, the same speech service, and the same **Release delay** and **Minimum hold time**. A press that is too short records nothing. The recording is kept in your list of past recordings like any other, but its words are never pasted anywhere or put in the transcript box. The transcript box keeps whatever was in it, including anything you typed. The **Record** button and the status line still tell you when Mutation is recording and transcribing.

One instruction can do several things at once. For example, "read aloud a bit louder, add a prompt called Shorten, and remove my Groq speech service".

## Checking the changes

The window lists each change on its own row, under the heading "If you choose Apply changes, the ticked changes below are made". Each row has:

- A tick box with the name of the setting and, in brackets, the Settings page it is on. For example, **Timeout seconds (AI assistance)**. So two settings with the same name never sound the same. Every box starts ticked.
- Where to find the setting in the Settings window: the page, then the setting. For example, "Text to Speech, Rate".
- The **Current value** and the **New value**, side by side.

The value boxes are read-only text boxes, so you can read long text line by line with your screen reader, and ZoomText follows the text cursor. When you move to a row, your screen reader reads the setting, its page and both values. The tick box tells you whether it is ticked.

When the window opens, the **Apply changes** button has focus. Your screen reader tells you what it will do, for example "Applies 3 ticked changes. 1 part was not changed. Press Tab to review." If you unticked every box, it says "No changes are ticked, so nothing will be changed."

Untick any change you do not want. Then:

- Press **Apply changes** (or **Enter**) to make the ticked changes. They take effect at once, with no restart.
- Press **Reject** (or **Escape**) to change nothing.

If you press **Apply changes** with every box unticked, nothing is changed, and Mutation tells you so: "No changes were ticked, so nothing was changed."

Some changes need each other. For example, a new AI model and a prompt moved onto it. If you untick one and keep the other, Mutation changes nothing and tells you which one needs the other. Tick it again, or untick both. The message goes away as soon as you change a tick.

Anything Mutation could not do is listed under its own heading, "These parts were not changed". Each of these rows is called **Not changed** and has no tick box. Move to its **Reason** box to hear why. If nothing at all can be changed, the heading says "Nothing in your request can be changed", and the window shows only those reasons and a **Close** button. **Close** has focus and tells you the same thing.

Once in a while, your settings change after Mutation checked what you said. Then **Apply changes** cannot work, and Mutation says "Your settings changed after the voice command was checked, so nothing was changed. Try the command again." Only the **Close** button is left, and it has focus. Press **Enter** to close the window, then hold **Alt+A** and say it again.

## What can never be changed by voice

Some settings are never sent to the AI model and can never be changed this way:

- **API keys** (the long passwords that let Mutation use online services).
- **Service addresses**, such as a speech service's web address or the OCR endpoint. A wrong address could send your key to a different company.
- **The provider of a speech service you already have.** You can still add a new speech service by voice and choose its provider then.
- **The size and position of the main window.**
- **Values Mutation keeps for itself**, such as the number behind each prompt.

If you ask for one of these, the window shows it as **Not changed** and says why.

Mutation also refuses a value the service could not use. For example, the temperature of an AI model (how much its answers vary) can go up to 2 for an OpenAI model, but only up to 1 for an Anthropic model. If you ask for 1.5 on an Anthropic model, or move a model with a temperature of 1.5 to Anthropic, the window shows it as **Not changed**.

If you add a speech service by voice and do not say which provider it uses, Mutation starts it as OpenAI, just as adding one in Settings does. The window shows the provider on the new service's row, so you can untick it if that is not what you wanted.

## Undoing a voice change

Before it makes a voice change, Mutation saves a copy of all your settings. To go back:

1. Open the menu with **Alt**, then **H**.
2. Choose **Undo last voice settings change**.
3. Read the question and choose **Undo**.

This puts back *all* of your settings exactly as they were just before your last voice change. Anything you changed after it is undone too. That includes changes you made in the Settings window, and changes to your API keys (the long passwords that let Mutation use online services). Mutation asks first and says this.

Your later changes are not lost. Before it undoes anything, Mutation saves a copy of your settings as they are now, in the same **Backups** folder. If the copy cannot be saved, nothing is undone.

You can undo again to go back one more voice change. Mutation keeps the last 10. **Undo last voice settings change** is always in the menu. If there is nothing to undo, Mutation says "There is no voice settings change to undo."

### Putting back what you undid

Changed your mind about an undo? Open the menu and choose **Redo last voice settings undo**. Your settings go back to how they were just before your last undo, and they take effect at once. Mutation does not ask first, because it saves your current settings before it redoes, so **Undo last voice settings change** can take the redo back.

If you undid more than once, each redo goes forward one step. If there is nothing to redo, Mutation says "There is no voice settings undo to redo." A new voice change clears what you can redo.

## Choosing the AI model

The voice command uses an AI model to work out what you meant. It starts on Mutation's default model. To pick another, open **Settings**, go to **AI assistance**, and choose one in **Voice settings command model**. The default model is marked, for example "chat-latest (default)". If you later delete or rename that model, Mutation goes back to the default model.

## When it does not work

If the recording cannot be turned into text, or the AI model cannot be reached, you hear the failure beep and Mutation tells you what went wrong. If the recording cannot be turned into text, an **Error** dialog also opens with the details. The window of changes does not open, and nothing is changed. Try again in a moment.

You can also try the same recording again. Pick it in your list of past recordings and press **Retry transcription**. Mutation turns it into text again and works out the change from it, just like the first time, and the window of changes opens. Its words are still never pasted or put in the transcript box. The status line says "Transcribing the voice settings command again from the selected recording. Its words are not pasted."

If the Settings window, or another Mutation dialog, is still open when Mutation has worked out the change, you hear the failure beep and nothing is changed. Close the dialog, then hold **Alt+A** and say it again. More help is in [Troubleshooting](troubleshooting.md#changing-settings-by-voice-beeps-and-changes-nothing-because-a-dialog-is-open).

## Where to next

- [Keyboard shortcuts](keyboard-shortcuts.md) — change or turn off **Alt+A**.
- [The Settings window](settings.md) — every setting you can also change by hand.
- [Using AI prompts on your text](ai-prompts.md) — the AI models Mutation uses.
- [Troubleshooting](troubleshooting.md) — when something does not work.
