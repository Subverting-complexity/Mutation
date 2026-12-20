using Mutation.Ui.Core;
using System;
using System.IO;

namespace Mutation.Ui;

/// <param name="Purpose">
/// What the recording was made for. Read from the file name, so it survives a restart and a
/// Retry on a voice settings command recording runs the command again rather than pasting the
/// instruction as a dictation (issue #486).
/// </param>
public sealed record SpeechSession(string FilePath, DateTime Timestamp, RecordingPurpose Purpose = RecordingPurpose.Dictation)
{
        public string FileName => Path.GetFileName(FilePath);

        public string Extension => Path.GetExtension(FilePath);
}
