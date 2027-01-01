// This file is part of the open source dental practice management software derived from Open Dental.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Diagnostics;
using System.Threading;

namespace ImagingDeviceManager.TwainProtocol {
	///<summary>Notices that the thread that talks to a source no longer answers: a driver that hangs inside a call, for example. The thread itself cannot say
	///so, and the pipe of the 32-bit helper goes on answering meanwhile, because another thread serves it. A message that does nothing is sent to
	///the thread's window every few seconds (SendMessageTimeout with WM_NULL): a thread that waits for an exposure answers it, also inside a window
	///or a message loop of the driver's own, and a thread stuck in a call does not. Not noticed: a driver that waits for ever but takes messages meanwhile,
	///which looks like one that waits for an exposure. It only tells; it never ends anything, because the driver may hold
	///an exposure that was just taken.</summary>
	internal sealed class DriverThreadWatch:IDisposable {
		private const int ANSWER_TIMEOUT_MAX_MS=1000;
		private readonly IntPtr _hwnd;
		private readonly TimeSpan _after;
		private readonly Action<bool> _actionChanged;
		private readonly Stopwatch _stopwatchSinceAnswer=Stopwatch.StartNew();
		private readonly object _lock=new object();
		private readonly Timer _timer;
		private readonly int _periodMs;
		private bool _isSilent;
		private volatile bool _isDisposed;

		///<summary>hwnd: a window of the thread. after: how long it may be silent. actionChanged gets false when it was silent that long, and true when it
		///answers again, on a thread of the thread pool, never two at once.</summary>
		public DriverThreadWatch(IntPtr hwnd,TimeSpan after,Action<bool> actionChanged) {
			_hwnd=hwnd;
			_after=after;
			_actionChanged=actionChanged;
			_periodMs=(int)Math.Max(20,Math.Min(5000,after.TotalMilliseconds/6));
			_timer=new Timer(x => Check(),null,_periodMs,_periodMs);
		}

		private void Check() {
			if(!Monitor.TryEnter(_lock)) {
				return;//the check before this one still waits for its answer
			}
			try {
				if(_isDisposed) {
					return;
				}
				if(!NativeMethods.IsWindow(_hwnd) || NativeMethods.IsAnswering(_hwnd,Math.Min(ANSWER_TIMEOUT_MAX_MS,_periodMs))) {
					_stopwatchSinceAnswer.Restart();
					if(_isSilent) {
						_isSilent=false;
						_actionChanged(true);
					}
					return;
				}
				if(!_isSilent && !_isDisposed && _stopwatchSinceAnswer.Elapsed>=_after) {
					_isSilent=true;
					_actionChanged(false);
				}
			}
			finally {
				Monitor.Exit(_lock);
			}
		}

		///<summary>Never waits for a check that is under way, which may wait for this very thread.</summary>
		public void Dispose() {
			_isDisposed=true;
			_timer.Dispose();
		}
	}
}
