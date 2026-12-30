// WaveNotes: records the default microphone to a WAV file (winmm), and the recordings' files.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using NotePlugins;
using System.Threading;

namespace WaveNotes
{
    /// <summary>
    /// Records Windows' default microphone to a WAV file (16 kHz, 16-bit, mono; about 2 MB a minute) through
    /// winmm, so that the plugin needs no extra DLL. The file is written as the visit goes on, not held in memory.
    /// </summary>
    internal sealed class VisitRecorder : IDisposable
    {
        private const int SampleRate = 16000;
        private const int BytesPerSecond = SampleRate * 2;
        private const int HeaderSize = 44;
        private const int BufferCount = 8;
        private const int BufferSize = BytesPerSecond / 5; // 200 ms
        private const int DeviceSilentMs = 3000;

        private readonly AutoResetEvent _signal = new AutoResetEvent(false);
        private readonly IntPtr[] _headers = new IntPtr[BufferCount];
        private readonly IntPtr[] _buffers = new IntPtr[BufferCount];
        private readonly FileStream _file;
        private readonly Thread _thread;
        private IntPtr _device;
        private volatile bool _isStopping;
        private volatile int _peak;
        private long _bytes;
        private bool _isDisposed;

        public string FilePath { get; }
        /// <summary>Set when the recording ended by itself (microphone unplugged, disk full). What was recorded is kept.</summary>
        public volatile Exception Error;
        public bool HasEnded => !_thread.IsAlive;
        public TimeSpan Elapsed => TimeSpan.FromSeconds((double)Interlocked.Read(ref _bytes) / BytesPerSecond);

        public static bool HasMicrophone => waveInGetNumDevs() > 0;

        public VisitRecorder(string path)
        {
            FilePath = path;
            _file = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);
            try
            {
                WriteHeader(_file, 0);
                WaveFormat format = new WaveFormat
                {
                    FormatTag = 1, Channels = 1, SamplesPerSec = SampleRate, AvgBytesPerSec = BytesPerSecond, BlockAlign = 2, BitsPerSample = 16
                };
                Check(waveInOpen(out _device, WaveMapper, ref format, _signal.SafeWaitHandle.DangerousGetHandle(), IntPtr.Zero, CallbackEvent));
                for (int i = 0; i < BufferCount; i++)
                {
                    _buffers[i] = Marshal.AllocHGlobal(BufferSize);
                    _headers[i] = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(WaveHeader)));
                    Marshal.StructureToPtr(new WaveHeader { Data = _buffers[i], BufferLength = BufferSize }, _headers[i], false);
                    Check(waveInPrepareHeader(_device, _headers[i], Marshal.SizeOf(typeof(WaveHeader))));
                    Check(waveInAddBuffer(_device, _headers[i], Marshal.SizeOf(typeof(WaveHeader))));
                }
                Check(waveInStart(_device));
            }
            catch
            {
                ReleaseDevice();
                _file.Dispose();
                TryDelete(path);
                throw;
            }
            _thread = new Thread(Run) { IsBackground = true, Name = "WaveNotes recorder" };
            _thread.Start();
        }

        /// <summary>Loudest sample since the last call, 0 to 100.</summary>
        public int TakeLevel()
        {
            int peak = _peak;
            _peak = 0;
            return Math.Min(100, peak * 100 / short.MaxValue);
        }

        /// <summary>Stops and completes the file.</summary>
        public void Stop()
        {
            _isStopping = true;
            _signal.Set();
            _thread.Join();
        }

        public void Dispose()
        {
            if (_isDisposed)
            {
                return;
            }
            _isDisposed = true;
            Stop();
            _signal.Dispose();
        }

        private void Run()
        {
            byte[] chunk = new byte[BufferSize];
            int next = 0;
            Stopwatch sinceData = Stopwatch.StartNew();
            try
            {
                while (!_isStopping)
                {
                    _signal.WaitOne(500);
                    while (!_isStopping && TakeBuffer(next, chunk))
                    {
                        Check(waveInAddBuffer(_device, _headers[next], Marshal.SizeOf(typeof(WaveHeader))));
                        next = (next + 1) % BufferCount;
                        sinceData.Restart();
                    }
                    if (sinceData.ElapsedMilliseconds > DeviceSilentMs)
                    {
                        throw new IOException("The microphone stopped sending sound.");
                    }
                }
            }
            catch (Exception e)
            {
                Error = e;
            }
            try
            {
                waveInReset(_device); // hands back every buffer, the last one partly filled
                for (int i = 0; i < BufferCount; i++)
                {
                    if (!TakeBuffer((next + i) % BufferCount, chunk))
                    {
                        break;
                    }
                }
            }
            catch (Exception e)
            {
                Error = Error ?? e;
            }
            ReleaseDevice();
            try
            {
                WriteHeader(_file, Interlocked.Read(ref _bytes));
                _file.Dispose();
            }
            catch (Exception e)
            {
                Error = Error ?? e;
            }
        }

        private bool TakeBuffer(int index, byte[] chunk)
        {
            WaveHeader header = (WaveHeader)Marshal.PtrToStructure(_headers[index], typeof(WaveHeader));
            if ((header.Flags & HeaderDone) == 0)
            {
                return false;
            }
            int count = Math.Min(header.BytesRecorded, chunk.Length);
            Marshal.Copy(header.Data, chunk, 0, count);
            _file.Write(chunk, 0, count);
            Interlocked.Add(ref _bytes, count);
            int peak = _peak;
            for (int i = 0; i + 1 < count; i += 2)
            {
                peak = Math.Max(peak, Math.Abs((int)BitConverter.ToInt16(chunk, i)));
            }
            _peak = peak;
            return true;
        }

        private void ReleaseDevice()
        {
            if (_device != IntPtr.Zero)
            {
                waveInReset(_device);
            }
            for (int i = 0; i < BufferCount; i++)
            {
                if (_headers[i] != IntPtr.Zero)
                {
                    waveInUnprepareHeader(_device, _headers[i], Marshal.SizeOf(typeof(WaveHeader)));
                    Marshal.FreeHGlobal(_headers[i]);
                    _headers[i] = IntPtr.Zero;
                }
                if (_buffers[i] != IntPtr.Zero)
                {
                    Marshal.FreeHGlobal(_buffers[i]);
                    _buffers[i] = IntPtr.Zero;
                }
            }
            if (_device != IntPtr.Zero)
            {
                waveInClose(_device);
                _device = IntPtr.Zero;
            }
        }

        internal static void WriteHeader(Stream stream, long dataLength)
        {
            stream.Position = 0;
            BinaryWriter writer = new BinaryWriter(stream, Encoding.ASCII, leaveOpen: true);
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write((uint)(dataLength + HeaderSize - 8));
            writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)1);
            writer.Write(SampleRate);
            writer.Write(BytesPerSecond);
            writer.Write((short)2);
            writer.Write((short)16);
            writer.Write(Encoding.ASCII.GetBytes("data"));
            writer.Write((uint)dataLength);
            writer.Flush();
        }

        // ---------------------------------------------------------------- files

        /// <summary>The name ties a recording to its user and patient, so that one cut off by a log-off or a crash
        /// is only ever offered to the same user for the same patient.</summary>
        public static string NewFilePath(string folder, long userNum, long patNum)
        {
            Directory.CreateDirectory(folder);
            return Path.Combine(folder, userNum + "_" + patNum + "_" + Guid.NewGuid().ToString("N") + ".wav");
        }

        public static string FindUnfinished(string folder, long userNum, long patNum)
        {
            if (!Directory.Exists(folder))
            {
                return null;
            }
            return new DirectoryInfo(folder).GetFiles(userNum + "_" + patNum + "_*.wav")
                .Where(x => x.Length > HeaderSize + BytesPerSecond)
                .OrderByDescending(x => x.CreationTimeUtc)
                .Select(x => x.FullName)
                .FirstOrDefault(RepairHeader);
        }

        /// <summary>Recordings are patient data: whatever unfinished recording is left after a day is deleted (the "kept" sub folder of
        /// DeleteRecordingAfterDraft=false is the office's to manage).</summary>
        public static void DeleteOld(string folder)
        {
            if (!Directory.Exists(folder))
            {
                return;
            }
            foreach (FileInfo file in new DirectoryInfo(folder).GetFiles("*.wav").Where(x => x.LastWriteTimeUtc < DateTime.UtcNow.AddDays(-1)))
            {
                TryDelete(file.FullName);
            }
        }

        /// <summary>Moves a finished recording into the "kept" sub folder (DeleteRecordingAfterDraft=false), out of reach of FindUnfinished and
        /// DeleteOld. Returns false (and logs) when it cannot be moved; the caller then deletes it.</summary>
        public static bool TryKeep(string path)
        {
            try
            {
                string kept = Path.Combine(Path.GetDirectoryName(path), "kept");
                Directory.CreateDirectory(kept);
                File.Move(path, Path.Combine(kept, Path.GetFileName(path)));
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                ErrorLog.Write(e);
                return false;
            }
        }

        public static void TryDelete(string path)
        {
            try
            {
                File.Delete(path);
            }
            catch (IOException e)
            {
                ErrorLog.Write(e);
            }
            catch (UnauthorizedAccessException e)
            {
                ErrorLog.Write(e);
            }
        }

        /// <summary>A recording cut off by a crash still has the empty header. False when the file is in use.</summary>
        private static bool RepairHeader(string path)
        {
            try
            {
                DateTime lastWrite = File.GetLastWriteTimeUtc(path);
                using (FileStream file = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    WriteHeader(file, file.Length - HeaderSize);
                }
                File.SetLastWriteTimeUtc(path, lastWrite);
                return true;
            }
            catch (IOException)
            {
                return false;
            }
        }

        // ---------------------------------------------------------------- winmm

        private const uint CallbackEvent = 0x50000;
        private const int HeaderDone = 1;
        private static readonly IntPtr WaveMapper = new IntPtr(-1);

        private static void Check(int result)
        {
            if (result != 0)
            {
                StringBuilder text = new StringBuilder(256);
                waveInGetErrorText(result, text, text.Capacity);
                throw new IOException("Microphone error " + result + ": " + text);
            }
        }

        [StructLayout(LayoutKind.Sequential, Pack = 2)]
        private struct WaveFormat
        {
            public short FormatTag;
            public short Channels;
            public int SamplesPerSec;
            public int AvgBytesPerSec;
            public short BlockAlign;
            public short BitsPerSample;
            public short ExtraSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WaveHeader
        {
            public IntPtr Data;
            public int BufferLength;
            public int BytesRecorded;
            public IntPtr User;
            public int Flags;
            public int Loops;
            public IntPtr Next;
            public IntPtr Reserved;
        }

        [DllImport("winmm.dll")] private static extern int waveInGetNumDevs();
        [DllImport("winmm.dll")] private static extern int waveInOpen(out IntPtr device, IntPtr deviceId, ref WaveFormat format, IntPtr callback, IntPtr instance, uint flags);
        [DllImport("winmm.dll")] private static extern int waveInPrepareHeader(IntPtr device, IntPtr header, int size);
        [DllImport("winmm.dll")] private static extern int waveInUnprepareHeader(IntPtr device, IntPtr header, int size);
        [DllImport("winmm.dll")] private static extern int waveInAddBuffer(IntPtr device, IntPtr header, int size);
        [DllImport("winmm.dll")] private static extern int waveInStart(IntPtr device);
        [DllImport("winmm.dll")] private static extern int waveInReset(IntPtr device);
        [DllImport("winmm.dll")] private static extern int waveInClose(IntPtr device);
        [DllImport("winmm.dll", CharSet = CharSet.Unicode, EntryPoint = "waveInGetErrorTextW")] private static extern int waveInGetErrorText(int error, StringBuilder text, int size);
    }
}
