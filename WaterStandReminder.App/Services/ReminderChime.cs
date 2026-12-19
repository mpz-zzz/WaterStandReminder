using System.Diagnostics;
using System.IO;
using System.Media;
using System.Threading;

namespace WaterStandReminder.App.Services;

internal static class ReminderChime
{
    internal sealed record Tone(string Id, string Label);

    public static IReadOnlyList<Tone> Tones { get; } =
    [
        new("Wood", "暖木轻敲"),
        new("Felt", "柔音钢琴"),
        new("Pop", "双声气泡"),
        new("Bird", "林间鸟鸣"),
        new("Harp", "轻拨琴弦"),
        new("Bowl", "静心钟声"),
        new("WaterDrop", "清澈水滴")
    ];

    public static string Resolve(string? name)
        => Tones.FirstOrDefault(tone => tone.Id == name)?.Id ?? "WaterDrop";

    private static int _playing;

    public static async Task PlayAsync(string name)
    {
        // Simultaneous reminders share one chime. Keep the stream alive until it ends.
        if (Interlocked.Exchange(ref _playing, 1) != 0) return;

        await Task.Run(() =>
        {
            try
            {
                using var wav = typeof(ReminderChime).Assembly.GetManifestResourceStream($"{Resolve(name)}.wav");
                if (wav is null) return; // SoundPlayer defaults to a system beep without a source.

                using var player = new SoundPlayer(wav);
                player.PlaySync();
            }
            catch (Exception ex) when (ex is InvalidOperationException or IOException or TimeoutException)
            {
                Trace.TraceWarning("Reminder sound unavailable: {0}", ex.Message);
            }
            finally
            {
                Interlocked.Exchange(ref _playing, 0);
            }
        });
    }
}
