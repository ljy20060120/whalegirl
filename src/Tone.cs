using System;
using System.IO;
using System.Media;
using System.Threading;

namespace WhaleGirl
{
    /// <summary>
    /// Small, layered synthesized sounds. Everything is generated in memory, so the pet
    /// stays self-contained and audio failures can never affect the UI thread.
    /// </summary>
    internal static class Tone
    {
        private const int Rate = 44100;
        private static readonly object Gate = new object();
        private static DateTime _lastBilling = DateTime.MinValue;

        private struct Voice
        {
            public double Start;
            public double Duration;
            public double From;
            public double To;
            public double Gain;
            public double VibratoRate;
            public double VibratoDepth;
            public bool Sparkle;
        }

        public static void Press()
        {
            Play(0.16, new[]
            {
                Note(0.000, 0.13, 760.0, 510.0, 0.32),
                Note(0.018, 0.10, 1140.0, 820.0, 0.09)
            });
        }

        public static void Billing()
        {
            lock (Gate)
            {
                DateTime now = DateTime.UtcNow;
                if ((now - _lastBilling).TotalMilliseconds < 120)
                {
                    return;
                }
                _lastBilling = now;
            }

            Play(0.34, new[]
            {
                Note(0.000, 0.17, 783.99, 783.99, 0.24),
                Note(0.070, 0.24, 1174.66, 1174.66, 0.23),
                Sparkle(0.115, 0.20, 1567.98, 1567.98, 0.10)
            });
        }

        public static void Alert()
        {
            Voice first = Note(0.000, 0.24, 493.88, 440.00, 0.23);
            first.VibratoRate = 5.2;
            first.VibratoDepth = 0.012;
            Voice second = Note(0.145, 0.30, 369.99, 329.63, 0.25);
            second.VibratoRate = 4.6;
            second.VibratoDepth = 0.010;
            Play(0.48, new[] { first, second });
        }

        public static void Arrival()
        {
            Play(0.62, new[]
            {
                Note(0.000, 0.18, 1046.50, 1046.50, 0.20),
                Note(0.085, 0.20, 1318.51, 1318.51, 0.20),
                Note(0.170, 0.30, 1567.98, 1567.98, 0.22),
                Sparkle(0.245, 0.28, 2093.00, 2093.00, 0.08)
            });
        }

        /// <summary>A tiny rising "boop" used when she is petted.</summary>
        public static void Pet()
        {
            Play(0.28, new[]
            {
                Note(0.000, 0.12, 620.0, 880.0, 0.23),
                Note(0.075, 0.18, 930.0, 1240.0, 0.20),
                Sparkle(0.130, 0.15, 1860.0, 1860.0, 0.06)
            });
        }

        /// <summary>QA hook: renders one named cue without opening an audio device.</summary>
        internal static byte[] RenderPreview(string name)
        {
            switch (name)
            {
                case "press":
                    return Render(0.16, new[]
                    {
                        Note(0.000, 0.13, 760.0, 510.0, 0.32),
                        Note(0.018, 0.10, 1140.0, 820.0, 0.09)
                    });
                case "billing":
                    return Render(0.34, new[]
                    {
                        Note(0.000, 0.17, 783.99, 783.99, 0.24),
                        Note(0.070, 0.24, 1174.66, 1174.66, 0.23),
                        Sparkle(0.115, 0.20, 1567.98, 1567.98, 0.10)
                    });
                case "alert":
                    Voice first = Note(0.000, 0.24, 493.88, 440.00, 0.23);
                    first.VibratoRate = 5.2;
                    first.VibratoDepth = 0.012;
                    Voice second = Note(0.145, 0.30, 369.99, 329.63, 0.25);
                    second.VibratoRate = 4.6;
                    second.VibratoDepth = 0.010;
                    return Render(0.48, new[] { first, second });
                case "arrival":
                    return Render(0.62, new[]
                    {
                        Note(0.000, 0.18, 1046.50, 1046.50, 0.20),
                        Note(0.085, 0.20, 1318.51, 1318.51, 0.20),
                        Note(0.170, 0.30, 1567.98, 1567.98, 0.22),
                        Sparkle(0.245, 0.28, 2093.00, 2093.00, 0.08)
                    });
                case "pet":
                    return Render(0.28, new[]
                    {
                        Note(0.000, 0.12, 620.0, 880.0, 0.23),
                        Note(0.075, 0.18, 930.0, 1240.0, 0.20),
                        Sparkle(0.130, 0.15, 1860.0, 1860.0, 0.06)
                    });
                default:
                    return new byte[0];
            }
        }

        private static Voice Note(double start, double duration, double from, double to, double gain)
        {
            Voice voice = new Voice();
            voice.Start = start;
            voice.Duration = duration;
            voice.From = from;
            voice.To = to;
            voice.Gain = gain;
            return voice;
        }

        private static Voice Sparkle(double start, double duration, double from, double to, double gain)
        {
            Voice voice = Note(start, duration, from, to, gain);
            voice.Sparkle = true;
            return voice;
        }

        private static void Play(double seconds, Voice[] voices)
        {
            byte[] wav;
            try
            {
                wav = Render(seconds, voices);
            }
            catch (Exception)
            {
                return;
            }

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    using (MemoryStream clip = new MemoryStream(wav))
                    using (SoundPlayer player = new SoundPlayer(clip))
                    {
                        player.PlaySync();
                    }
                }
                catch (Exception)
                {
                    // No output device, or audio is blocked: stay silent.
                }
            });
        }

        private static byte[] Render(double seconds, Voice[] voices)
        {
            int total = Math.Max(1, (int)Math.Ceiling(seconds * Rate));
            double[] mix = new double[total];
            uint noise = 0x9E3779B9u;

            foreach (Voice voice in voices)
            {
                int start = Math.Max(0, (int)Math.Round(voice.Start * Rate));
                int count = Math.Min((int)Math.Round(voice.Duration * Rate), total - start);
                if (count <= 0 || start >= total)
                {
                    continue;
                }

                double phase = 0.0;
                double attack = Math.Min(0.010, voice.Duration * 0.22);
                double release = Math.Min(0.105, voice.Duration * 0.55);

                for (int i = 0; i < count; i++)
                {
                    double t = (double)i / Rate;
                    double progress = (double)i / Math.Max(1, count - 1);
                    double frequency = voice.From + (voice.To - voice.From) * Math.Pow(progress, 0.62);
                    if (voice.VibratoDepth > 0.0)
                    {
                        frequency *= 1.0 + voice.VibratoDepth *
                            Math.Sin(2.0 * Math.PI * voice.VibratoRate * t);
                    }

                    phase += 2.0 * Math.PI * frequency / Rate;
                    double sample = Math.Sin(phase) +
                                    0.24 * Math.Sin(2.0 * phase + 0.15) +
                                    0.075 * Math.Sin(3.0 * phase + 0.45);
                    if (voice.Sparkle)
                    {
                        sample += 0.42 * Math.Sin(4.03 * phase + 0.10);
                    }

                    noise ^= noise << 13;
                    noise ^= noise >> 17;
                    noise ^= noise << 5;
                    sample += ((noise & 0xFFFF) / 32767.5 - 1.0) * 0.006;

                    double envelope = Envelope(t, voice.Duration, attack, release);
                    mix[start + i] += sample * envelope * voice.Gain;
                }
            }

            byte[] data = new byte[total * 2];
            int cursor = 0;
            for (int i = 0; i < total; i++)
            {
                double value = Math.Tanh(mix[i] * 1.35);
                short sample = (short)Math.Max(short.MinValue,
                    Math.Min(short.MaxValue, value * short.MaxValue * 0.86));
                data[cursor++] = (byte)(sample & 0xFF);
                data[cursor++] = (byte)((sample >> 8) & 0xFF);
            }

            MemoryStream stream = new MemoryStream();
            BinaryWriter writer = new BinaryWriter(stream);
            writer.Write(new[] { 'R', 'I', 'F', 'F' });
            writer.Write(36 + data.Length);
            writer.Write(new[] { 'W', 'A', 'V', 'E' });
            writer.Write(new[] { 'f', 'm', 't', ' ' });
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)1);
            writer.Write(Rate);
            writer.Write(Rate * 2);
            writer.Write((short)2);
            writer.Write((short)16);
            writer.Write(new[] { 'd', 'a', 't', 'a' });
            writer.Write(data.Length);
            writer.Write(data);
            writer.Flush();
            byte[] wav = stream.ToArray();
            writer.Dispose();
            stream.Dispose();
            return wav;
        }

        private static double Envelope(double t, double duration, double attack, double release)
        {
            double envelope = 1.0;
            if (t < attack)
            {
                envelope = Math.Sin((t / Math.Max(0.0001, attack)) * Math.PI * 0.5);
            }
            double remaining = duration - t;
            if (remaining < release)
            {
                double tail = Math.Max(0.0, remaining / Math.Max(0.0001, release));
                envelope *= Math.Sin(tail * Math.PI * 0.5);
            }
            return Math.Max(0.0, envelope);
        }
    }
}