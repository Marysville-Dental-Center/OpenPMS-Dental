// The complete run opens a thousand windows: they stand on a desktop of their own, where nobody sees them and no key press reaches them, and the process can start no other program.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace ApiTrialTests.Windows {
	public static class OwnDesktop {
		private const uint GENERIC_ALL=0x10000000;
		private const int CLASS_EXTENDED_LIMITS=9;
		private const uint LIMIT_ACTIVE_PROCESS=0x8;
		private const int CLASS_INTERFACE_LIMITS=4;
		///<summary>Reading and writing the clipboard, the system's and the display's settings, and ending the Windows session.</summary>
		private const uint LIMITS_INTERFACE=0x2|0x4|0x8|0x10|0x80;
		private static IntPtr _desktop;

		[DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
		private static extern IntPtr CreateDesktopW(string name,IntPtr device,IntPtr devMode,int flags,uint access,IntPtr security);
		[DllImport("user32.dll",SetLastError=true)]
		private static extern bool SetThreadDesktop(IntPtr desktop);
		[DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
		private static extern IntPtr CreateJobObjectW(IntPtr security,string? name);
		[DllImport("kernel32.dll",SetLastError=true)]
		private static extern bool SetInformationJobObject(IntPtr job,int kind,ref JobLimits limits,int length);
		[DllImport("kernel32.dll",EntryPoint="SetInformationJobObject",SetLastError=true)]
		private static extern bool SetInterfaceLimits(IntPtr job,int kind,ref uint limits,int length);
		[DllImport("kernel32.dll",SetLastError=true)]
		private static extern bool AssignProcessToJobObject(IntPtr job,IntPtr process);
		[DllImport("kernel32.dll")]
		private static extern IntPtr GetCurrentProcess();
		[DllImport("kernel32.dll",SetLastError=true)]
		private static extern IntPtr CreateThread(IntPtr security,UIntPtr stack,ThreadStart threadStart,IntPtr parameter,uint flags,out uint threadId);
		[DllImport("kernel32.dll",SetLastError=true)]
		private static extern bool CloseHandle(IntPtr handle);
		[DllImport("ole32.dll")]
		private static extern int OleInitialize(IntPtr reserved);
		private const uint STACK_SIZE_IS_RESERVED=0x10000;
		private const uint STACK_SIZE=8*1024*1024;

		private delegate uint ThreadStart(IntPtr parameter);
		///<summary>Windows calls it, so it must not be collected.</summary>
		private static ThreadStart? _threadStart;

		///<summary>JOBOBJECT_EXTENDED_LIMIT_INFORMATION.</summary>
		[StructLayout(LayoutKind.Sequential)]
		private struct JobLimits {
			public long PerProcessUserTime;
			public long PerJobUserTime;
			public uint Flags;
			public UIntPtr MinimumWorkingSet;
			public UIntPtr MaximumWorkingSet;
			public uint ActiveProcesses;
			public UIntPtr Affinity;
			public uint PriorityClass;
			public uint SchedulingClass;
			public ulong ReadOperations;
			public ulong WriteOperations;
			public ulong OtherOperations;
			public ulong ReadBytes;
			public ulong WriteBytes;
			public ulong OtherBytes;
			public UIntPtr ProcessMemory;
			public UIntPtr JobMemory;
			public UIntPtr PeakProcessMemory;
			public UIntPtr PeakJobMemory;
		}

		///<summary>From here on Windows refuses to start a program for this process, a browser included: a window that needs one says so. The clipboard of whoever works at this computer is neither read nor
		///written, and no setting of the computer is changed.</summary>
		public static void LeaveComputerAlone() {
			uint limitsInterface=LIMITS_INTERFACE;
			IntPtr job=CreateJobObjectW(IntPtr.Zero,null);
			JobLimits jobLimits=new JobLimits { Flags=LIMIT_ACTIVE_PROCESS,ActiveProcesses=1 };
			if(job==IntPtr.Zero || !SetInformationJobObject(job,CLASS_EXTENDED_LIMITS,ref jobLimits,Marshal.SizeOf<JobLimits>())
				|| !SetInterfaceLimits(job,CLASS_INTERFACE_LIMITS,ref limitsInterface,sizeof(uint)) || !AssignProcessToJobObject(job,GetCurrentProcess())) {
				throw new Win32Exception();
			}
		}

		///<summary>A thread for windows, on the desktop. .NET makes a single-threaded one with a window of COM's already in it, and such a thread can't change its desktop any more: so Windows makes it, and COM
		///begins in it afterwards.</summary>
		public static void StartThread(Action action) {
			_threadStart=_ => {
				Enter();
				Marshal.ThrowExceptionForHR(OleInitialize(IntPtr.Zero));
				action();
				return 0;
			};
			IntPtr handle=CreateThread(IntPtr.Zero,(UIntPtr)STACK_SIZE,_threadStart,IntPtr.Zero,STACK_SIZE_IS_RESERVED,out uint _);
			if(handle==IntPtr.Zero) {
				throw new Win32Exception();
			}
			CloseHandle(handle);
		}

		///<summary>For this thread, which must have no window yet. The desktop goes with the process.</summary>
		public static void Enter() {
			if(_desktop==IntPtr.Zero) {
				_desktop=CreateDesktopW("opms-api-trial-"+Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture),IntPtr.Zero,IntPtr.Zero,0,GENERIC_ALL,IntPtr.Zero);
			}
			if(_desktop==IntPtr.Zero || !SetThreadDesktop(_desktop)) {
				throw new Win32Exception();
			}
		}
	}
}
