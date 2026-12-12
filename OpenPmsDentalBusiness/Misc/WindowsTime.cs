using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using CodeBase;
using OpenPmsDentalBusiness;

///<summary>Sets this computer's clock, only through TrySetUtc. The program never sets the clock by itself: Windows Time keeps it (recommended), and
///the manual time window's button reaches TrySetUtc only through TimeSyncCheck.TrySetManual, from a measurement taken on that click, after the
///checks of TimeSyncCheck.GetManualSetOffer and a confirmation (docs/specs/ehr-rebuild-plan.md, sections 4.4 and 4.5).</summary>
public class WindowsTime {
	///<summary>ERROR_PRIVILEGE_NOT_HELD: the account does not hold "Change the system time" (SE_SYSTEMTIME_NAME), or holds it only elevated.</summary>
	public const int ERROR_PRIVILEGE_NOT_HELD=1314;

	[DllImport("kernel32.dll",SetLastError=true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	private extern static bool SetSystemTime(ref SYSTEMTIME lpSystemTime);

	[StructLayout(LayoutKind.Sequential)]
	private struct SYSTEMTIME {
		public ushort wYear;
		public ushort wMonth;
		public ushort wDayOfWeek;
		public ushort wDay;
		public ushort wHour;
		public ushort wMinute;
		public ushort wSecond;
		public ushort wMilliseconds;
	}

	///<summary>The seam to Windows: sets the clock to a UTC time and returns 0, or returns the Win32 error code. TrySetUtc is its only caller, and
	///tests replace it before any test runs, so no test sets the clock.</summary>
	public static Func<DateTime,int> FuncSetSystemTimeUtc=SetSystemTimeUtcNative;
	///<summary>The seam to the Event Log, which tests replace too.</summary>
	public static Action<string> ActionWriteEventLog=WriteEventLogNative;

	public WindowsTime() {
	}

	///<summary>Sets this computer's clock to newTimeUtc with SetSystemTime, which takes UTC, so no daylight-saving change can make it ambiguous
	///(SetLocalTime, which Open Dental called once, needs two calls across one). A local time is converted to UTC first; an unspecified one counts
	///as UTC. Returns true when Windows set the clock, and writes the Event Log entry. Otherwise returns false with the reason in error: Windows'
	///own result is checked, so a failure is never silent. Never asks for elevation and never changes user rights.</summary>
	public static bool TrySetUtc(DateTime newTimeUtc,out string error) {
		error="";
		DateTime dateTimeUtc=newTimeUtc;
		if(dateTimeUtc.Kind==DateTimeKind.Local) {
			dateTimeUtc=dateTimeUtc.ToUniversalTime();
		}
		dateTimeUtc=DateTime.SpecifyKind(dateTimeUtc,DateTimeKind.Utc);
		int win32Error;
		try {
			win32Error=FuncSetSystemTimeUtc(dateTimeUtc);
		}
		catch(Exception ex) {
			error=Lans.g("WindowsTime","The clock was not set:")+" "+ex.Message;
			return false;
		}
		if(win32Error!=0) {
			error=GetSetErrorText(win32Error);
			return false;
		}
		ActionWriteEventLog("System date and time set to:  "+dateTimeUtc.ToString("yyyy-MM-dd HH:mm:ss.fff",CultureInfo.InvariantCulture)+" UTC ("
			+dateTimeUtc.ToLocalTime().ToString("MM/dd/yyyy hh:mm:ss.fff tt",CultureInfo.InvariantCulture)+" local).");
		return true;
	}

	///<summary>The message for a Win32 error of SetSystemTime. ERROR_PRIVILEGE_NOT_HELD says who can set the clock.</summary>
	public static string GetSetErrorText(int win32Error) {
		if(win32Error==ERROR_PRIVILEGE_NOT_HELD) {
			return Lans.g("WindowsTime","The clock was not set: this account may not change the system time. Only an administrator running the program "
				+"elevated (Run as administrator), or an account given \"Change the system time\" in Local Security Policy, can set the clock.")
				+" (Windows error "+win32Error+")";
		}
		string message;
		try {
			message=new Win32Exception(win32Error).Message;
		}
		catch(Exception ex) {
			ex.DoNothing();
			message="";
		}
		return Lans.g("WindowsTime","The clock was not set:")+" "+message+" (Windows error "+win32Error+")";
	}

	///<summary>The real call. Reached only through FuncSetSystemTimeUtc.</summary>
	private static int SetSystemTimeUtcNative(DateTime dateTimeUtc) {
		SYSTEMTIME systemTime=new SYSTEMTIME();
		systemTime.wYear=(ushort)dateTimeUtc.Year;
		systemTime.wMonth=(ushort)dateTimeUtc.Month;
		systemTime.wDayOfWeek=(ushort)dateTimeUtc.DayOfWeek;
		systemTime.wDay=(ushort)dateTimeUtc.Day;
		systemTime.wHour=(ushort)dateTimeUtc.Hour;
		systemTime.wMinute=(ushort)dateTimeUtc.Minute;
		systemTime.wSecond=(ushort)dateTimeUtc.Second;
		systemTime.wMilliseconds=(ushort)dateTimeUtc.Millisecond;
		if(SetSystemTime(ref systemTime)) {
			return 0;
		}
		int win32Error=Marshal.GetLastWin32Error();
		if(win32Error==0) {
			return -1;//Failed without a code.
		}
		return win32Error;
	}

	///<summary>Writes through ProgramNames.EventLogSource. A computer where the source is not registered gets no entry.</summary>
	private static void WriteEventLogNative(string messageText) {
		try {
			EventLog.WriteEntry(CodeBase.ProgramNames.EventLogSource,messageText,EventLogEntryType.Information);
		}
		catch(Exception ex) {
			ex.DoNothing();
		}
	}
}

namespace OpenPmsDentalBusiness {
	///<summary>The time check (docs/specs/ehr-rebuild-plan.md, section 4). The setting TimeSyncMode is Off (the default) or Warn. Since OS-ALERTS
	///(docs/specs/od-service-jobs-api.md, section 3) the check itself is the OpenPMS API's ClockCheck: with Warn it compares the database server's
	///clock with the NTP server in the NistTimeServerUrl preference every 4 hours and raises a workflow alert when it is more than 5 seconds off;
	///the program's thread, its alerts and their tests went (ported to the service). What stays here is the setting and the manual window: it
	///measures, and its button sets this computer's clock only from a measurement taken on the click (PrepareManualSet, TrySetManual); nothing
	///sets a clock by itself, Windows Time does (section 4.4). GetManualSetOffer is a pure function. The rest reads or writes the setting, the
	///clock (through WindowsTime) and the Windows Time service.</summary>
	public class TimeSyncCheck {
		///<summary>The program's setting (forksetting; FORKSET-2 moved it from the preference row ForkTimeSyncMode): 0 Off, 1 Warn. A missing row or
		///any other value means Off.</summary>
		public const string KEY_NAME="TimeSyncMode";
		///<summary>The manual window sets the clock only for an offset of at least this many seconds...</summary>
		public const double MANUAL_SET_MIN_SECONDS=1;
		///<summary>...and at most this many (one hour). A larger error is fixed by hand in Windows.</summary>
		public const double MANUAL_SET_MAX_SECONDS=3600;
		///<summary>The set button's confirmation must be answered within this time of the button's own measurement, or nothing is set: an offset is
		///applied only while it still describes the clock.</summary>
		public static readonly TimeSpan ManualSetMaxAge=TimeSpan.FromMinutes(2);
		///<summary>The service name of Windows Time.</summary>
		public const string WINDOWS_TIME_SERVICE_NAME="W32Time";

		#region Setting
		///<summary>The setting. A missing row, a cache that is not loaded yet or any value but 1 reads as Off. Never throws.</summary>
		public static EnumTimeSyncMode GetMode() {
			Meth.NoCheckMiddleTierRole();
			return ParseMode(ForkSettings.GetCachedOrDefault(KEY_NAME,"0"));
		}

		///<summary>The mode of a stored value: "1" is Warn, anything else (missing, blank, 0, another number, text) is Off.</summary>
		public static EnumTimeSyncMode ParseMode(string value) {
			if((value??"").Trim()=="1") {
				return EnumTimeSyncMode.Warn;
			}
			return EnumTimeSyncMode.Off;
		}

		///<summary>Stores the setting through ForkSettings.Save (Setup; one security-log entry, "Database server clock check: Off to Warn"; the
		///preference signal), writing the row the first time. Returns true if the value changed. The OpenPMS API's ClockCheck reads it at each run
		///(OS-ALERTS).</summary>
		public static bool SaveMode(EnumTimeSyncMode mode) {
			Meth.NoCheckMiddleTierRole();
			if(GetMode()==mode) {
				return false;
			}
			return ForkSettings.Save(new List<ForkSetting> { new ForkSetting { SettingKey=KEY_NAME,
				SettingValue=((int)mode).ToString(CultureInfo.InvariantCulture) } },EnumPermType.Setup,"").Count>0;
		}
		#endregion Setting

		#region Decisions
		///<summary>What the manual window may do with the last reply. The button "Set this computer's clock" is enabled only when the reply was valid,
		///the offset is from MANUAL_SET_MIN_SECONDS to MANUAL_SET_MAX_SECONDS, the user has the Setup permission and Windows Time is disabled on this
		///computer (or not installed). A running Windows Time gets the advice to resync; a stopped one that is not disabled, the advice to start it
		///first, because w32tm /resync fails while it is stopped. Pure.</summary>
		public static TimeSetOffer GetManualSetOffer(NtpResult ntpResult,bool hasSetupPermission,EnumWindowsTimeState windowsTimeState) {
			TimeSetOffer timeSetOffer=new TimeSetOffer();
			if(ntpResult==null) {
				timeSetOffer.Message="Measure first.";
				return timeSetOffer;
			}
			if(!ntpResult.IsValid) {
				timeSetOffer.Message="The time server's last reply is not valid, so the clock cannot be set: "+ntpResult.Reason;
				return timeSetOffer;
			}
			if(double.IsNaN(ntpResult.OffsetSeconds) || double.IsInfinity(ntpResult.OffsetSeconds)) {
				timeSetOffer.Message="The time server's last reply gave no offset, so the clock cannot be set.";
				return timeSetOffer;
			}
			double offsetAbs=Math.Abs(ntpResult.OffsetSeconds);
			if(offsetAbs<MANUAL_SET_MIN_SECONDS) {
				timeSetOffer.Message="This computer's clock is within 1 second of "+ntpResult.Server+". There is nothing to set.";
				return timeSetOffer;
			}
			if(offsetAbs>MANUAL_SET_MAX_SECONDS) {
				timeSetOffer.Message="This computer's clock is more than an hour off "+ntpResult.Server+". Set the date and time by hand in Windows.";
				return timeSetOffer;
			}
			if(!hasSetupPermission) {
				timeSetOffer.Message="Setting the clock needs the Setup permission.";
				return timeSetOffer;
			}
			switch(windowsTimeState) {
				case EnumWindowsTimeState.Running:
					timeSetOffer.Message="Windows Time is running on this computer and keeps its clock. To correct the clock now, run "
						+"w32tm /resync as administrator.";
					return timeSetOffer;
				case EnumWindowsTimeState.Stopped:
					timeSetOffer.Message="Windows Time is stopped on this computer but not disabled, so Windows still sets the clock with it. As "
						+"administrator, start it (net start w32time), then run w32tm /resync.";
					return timeSetOffer;
				case EnumWindowsTimeState.Disabled:
				case EnumWindowsTimeState.NotInstalled:
					timeSetOffer.CanSet=true;
					timeSetOffer.Message="Windows Time is "+(windowsTimeState==EnumWindowsTimeState.Disabled ? "disabled" : "not installed")
						+" on this computer, so the clock can be set here. Another time program on this computer may change the clock again.";
					return timeSetOffer;
				default:
					timeSetOffer.Message="The Windows Time service of this computer could not be read, so the clock is not set here. To correct the "
						+"clock, run w32tm /resync as administrator.";
					return timeSetOffer;
			}
		}

		///<summary>The state of a Windows Time service from its status and start type. The start type decides first: on a computer outside a domain
		///Windows Time starts on demand, so it is often stopped although Windows still uses it to set the clock. Pure.</summary>
		public static EnumWindowsTimeState ToWindowsTimeState(ServiceControllerStatus status,ServiceStartMode serviceStartMode) {
			if(serviceStartMode==ServiceStartMode.Disabled) {
				return EnumWindowsTimeState.Disabled;
			}
			if(status==ServiceControllerStatus.Running || status==ServiceControllerStatus.StartPending
				|| status==ServiceControllerStatus.ContinuePending)
			{
				return EnumWindowsTimeState.Running;
			}
			return EnumWindowsTimeState.Stopped;
		}

		///<summary>The question before the manual window sets the clock: the server and the offset of the set button's own measurement, taken just
		///before (PrepareManualSet).</summary>
		public static string GetManualSetQuestion(NtpResult ntpResult) {
			string direction=ntpResult.OffsetSeconds>0 ? "behind" : "ahead of";
			return "Measured again just now: this computer's clock is "+FormatSeconds(Math.Abs(ntpResult.OffsetSeconds))+" seconds "+direction+" "
				+ntpResult.Server+".\r\n"
				+"Set this computer's clock to the time of "+ntpResult.Server+"?";
		}

		///<summary>Why the set button set nothing after its own measurement: the offer no longer holds (an invalid reply or no reply, an offset outside
		///1 second to 1 hour, no Setup permission, Windows Time not disabled), with the offer's reason.</summary>
		public static string GetManualSetRefusal(TimeSyncManualSet timeSyncManualSet) {
			string reason="Measure first.";
			if(timeSyncManualSet!=null && timeSyncManualSet.TimeSetOffer!=null && !string.IsNullOrEmpty(timeSyncManualSet.TimeSetOffer.Message)) {
				reason=timeSyncManualSet.TimeSetOffer.Message;
			}
			return "Measured again just now; the clock was not set. "+reason;
		}

		///<summary>The Setup audit entry after the manual window set the clock, with the old and the new time.</summary>
		public static string GetManualSetLogText(string server,DateTime dateTimeOldUtc,DateTime dateTimeNewUtc) {
			return "This computer's clock ("+Environment.MachineName+") was set from "
				+dateTimeOldUtc.ToString("yyyy-MM-dd HH:mm:ss.fff",CultureInfo.InvariantCulture)+" UTC to "
				+dateTimeNewUtc.ToString("yyyy-MM-dd HH:mm:ss.fff",CultureInfo.InvariantCulture)+" UTC, the time of "+server
				+" (Time Synchronization window).";
		}
		#endregion Decisions

		#region Measuring
		///<summary>One measurement of the manual window: the time server's reply and the database server's clock against this computer's. It only
		///measures; nothing here calls WindowsTime. The functions are the request, the database server's clock and this computer's clock.</summary>
		public static TimeSyncMeasurement Measure(Func<NtpResult> funcQueryNtp,Func<DateTime> funcServerNow,Func<DateTime> funcLocalNow) {
			TimeSyncMeasurement timeSyncMeasurement=new TimeSyncMeasurement();
			timeSyncMeasurement.NtpResult=funcQueryNtp()??NtpResult.NoReply("No result.");
			double serverOffsetMs=(funcServerNow()-funcLocalNow()).TotalMilliseconds;
			timeSyncMeasurement.DateTimeLocal=funcLocalNow();
			timeSyncMeasurement.DateTimeServer=timeSyncMeasurement.DateTimeLocal.AddMillisecondsNetFx(serverOffsetMs);
			double offsetSeconds=timeSyncMeasurement.NtpResult.OffsetSeconds;
			if(timeSyncMeasurement.NtpResult.IsValid && !double.IsNaN(offsetSeconds) && !double.IsInfinity(offsetSeconds)) {
				timeSyncMeasurement.DateTimeNtp=timeSyncMeasurement.DateTimeLocal.AddSecondsNetFx(offsetSeconds);
			}
			return timeSyncMeasurement;
		}

		///<summary>The message of the manual window for a measurement. Pure.</summary>
		public static string GetMeasureMessage(TimeSyncMeasurement timeSyncMeasurement) {
			NtpResult ntpResult=timeSyncMeasurement.NtpResult;
			List<string> listLines=new List<string>();
			if(!ntpResult.IsValid) {
				listLines.Add("No valid reply from the time server "+ntpResult.Server+": "+ntpResult.Reason);
			}
			else if(Math.Abs(ntpResult.OffsetSeconds)>=MANUAL_SET_MIN_SECONDS) {
				listLines.Add("This computer's clock is "+FormatSeconds(Math.Abs(ntpResult.OffsetSeconds))+" seconds off "+ntpResult.Server+".");
			}
			double serverOffsetSeconds=(timeSyncMeasurement.DateTimeServer-timeSyncMeasurement.DateTimeLocal).TotalSeconds;
			if(Math.Abs(serverOffsetSeconds)>0.99) {
				listLines.Add("The database server's clock is "+FormatSeconds(Math.Abs(serverOffsetSeconds))+" seconds off this computer's clock. "
					+"Let Windows Time keep the database server's clock, and turn on the check below.");
			}
			if(listLines.Count==0) {
				return "All times synchronized within one second. You may close this window.";
			}
			return string.Join("\r\n",listLines);
		}
		#endregion Measuring

		#region The set button
		///<summary>The set button's own measurement (section 4.5). The button never applies the window's last measurement, which may be hours old and
		///may describe a clock that has changed since: it measures again here, through the same functions as Measure, and checks GetManualSetOffer on
		///this fresh reply. Question shows this measurement's server and offset when the offer holds, and is "" otherwise (GetManualSetRefusal says
		///why). Only measures: nothing here sets the clock.</summary>
		public static TimeSyncManualSet PrepareManualSet(Func<NtpResult> funcQueryNtp,Func<DateTime> funcServerNow,Func<DateTime> funcLocalNow,
			bool hasSetupPermission,EnumWindowsTimeState windowsTimeState)
		{
			TimeSyncManualSet timeSyncManualSet=new TimeSyncManualSet();
			timeSyncManualSet.TimeSyncMeasurement=Measure(funcQueryNtp,funcServerNow,funcLocalNow);
			timeSyncManualSet.TimeSetOffer=GetManualSetOffer(timeSyncManualSet.TimeSyncMeasurement.NtpResult,hasSetupPermission,windowsTimeState);
			if(timeSyncManualSet.TimeSetOffer.CanSet) {
				timeSyncManualSet.Question=GetManualSetQuestion(timeSyncManualSet.TimeSyncMeasurement.NtpResult);
			}
			return timeSyncManualSet;
		}

		///<summary>Sets this computer's clock from the set button's own measurement (PrepareManualSet) and from nothing else: only when its offer held,
		///and only while it is at most ManualSetMaxAge old. timeSinceMeasured comes from a stopwatch started after that measurement (a change of the
		///clock does not move it), so a confirmation left open cannot apply an offset that no longer describes the clock. The new time is
		///funcUtcNow() plus the measured offset, set by WindowsTime.TrySetUtc, which checks Windows' result. Returns false with the reason in error,
		///having set nothing, otherwise. The old and the new time are for the Setup audit entry (GetManualSetLogText).</summary>
		public static bool TrySetManual(TimeSyncManualSet timeSyncManualSet,TimeSpan timeSinceMeasured,Func<DateTime> funcUtcNow,
			out DateTime dateTimeOldUtc,out DateTime dateTimeNewUtc,out string error)
		{
			dateTimeOldUtc=DateTime.MinValue;
			dateTimeNewUtc=DateTime.MinValue;
			if(timeSyncManualSet==null || timeSyncManualSet.TimeSyncMeasurement==null || timeSyncManualSet.TimeSetOffer==null
				|| !timeSyncManualSet.TimeSetOffer.CanSet)
			{
				error=GetManualSetRefusal(timeSyncManualSet);
				return false;
			}
			NtpResult ntpResult=timeSyncManualSet.TimeSyncMeasurement.NtpResult;
			//The offer was made from this reply; its rules are checked once more, so no other reply can reach the clock through a changed offer.
			double offsetAbs=ntpResult==null ? double.NaN : Math.Abs(ntpResult.OffsetSeconds);
			if(ntpResult==null || !ntpResult.IsValid || double.IsNaN(offsetAbs) || offsetAbs<MANUAL_SET_MIN_SECONDS || offsetAbs>MANUAL_SET_MAX_SECONDS) {
				error="The clock was not set: the measurement does not allow it. Measure again.";
				return false;
			}
			if(timeSinceMeasured<TimeSpan.Zero || timeSinceMeasured>ManualSetMaxAge) {
				error="The clock was not set: the measurement is more than "+ManualSetMaxAge.TotalMinutes.ToStringNetFx(CultureInfo.InvariantCulture)
					+" minutes old, so it may no longer describe the clock. Click the button again to measure again.";
				return false;
			}
			dateTimeOldUtc=funcUtcNow();
			if(dateTimeOldUtc.Kind==DateTimeKind.Local) {
				dateTimeOldUtc=dateTimeOldUtc.ToUniversalTime();
			}
			dateTimeOldUtc=DateTime.SpecifyKind(dateTimeOldUtc,DateTimeKind.Utc);
			dateTimeNewUtc=dateTimeOldUtc.AddSecondsNetFx(ntpResult.OffsetSeconds);
			return WindowsTime.TrySetUtc(dateTimeNewUtc,out error);
		}
		#endregion The set button

		#region Windows
		///<summary>Reads this computer's Windows Time service (its start type, then its status), as ODprintout reads the print spooler. Never throws.</summary>
		public static EnumWindowsTimeState GetWindowsTimeState() {
			Meth.NoCheckMiddleTierRole();
			ServiceController[] arrayServiceControllers=null;
			try {
				arrayServiceControllers=ServiceController.GetServices();
				ServiceController serviceController=arrayServiceControllers.FirstOrDefault(x => x.ServiceName.Equals(WINDOWS_TIME_SERVICE_NAME,StringComparison.OrdinalIgnoreCase));
				if(serviceController==null) {
					return EnumWindowsTimeState.NotInstalled;
				}
				return ToWindowsTimeState(serviceController.Status,serviceController.StartType);
			}
			catch(Exception ex) {
				ex.DoNothing();
				return EnumWindowsTimeState.Unknown;
			}
			finally {
				if(arrayServiceControllers!=null) {
					foreach(ServiceController serviceController in arrayServiceControllers) {
						serviceController.Dispose();
					}
				}
			}
		}
		#endregion Windows

		///<summary>Seconds for a message: one decimal, the decimal point of the user's culture.</summary>
		private static string FormatSeconds(double seconds) {
			return seconds.ToStringNetFx("0.#",CultureInfo.CurrentCulture);
		}
	}

	///<summary>The time check's setting (TimeSyncMode). Stored as its number.</summary>
	public enum EnumTimeSyncMode {
		///<summary>0 - No check (the default).</summary>
		Off=0,
		///<summary>1 - The OpenPMS API checks the database server's clock every 4 hours and raises an alert when it is more than 5 seconds off
		///(ClockCheck, OS-ALERTS).</summary>
		Warn=1,
	}

	///<summary>The Windows Time service of this computer, as the manual window needs it.</summary>
	public enum EnumWindowsTimeState {
		///<summary>Could not be read.</summary>
		Unknown,
		///<summary>Running (or starting).</summary>
		Running,
		///<summary>Stopped, but not disabled: Windows starts it when it sets the clock.</summary>
		Stopped,
		///<summary>Disabled: nothing of Windows sets the clock.</summary>
		Disabled,
		///<summary>Not installed on this computer.</summary>
		NotInstalled,
	}

	///<summary>Whether the manual window may set the clock, and what it says.</summary>
	public class TimeSetOffer {
		public bool CanSet;
		public string Message="";
	}

	///<summary>One measurement of the manual window.</summary>
	public class TimeSyncMeasurement {
		public NtpResult NtpResult;
		public DateTime DateTimeLocal;
		public DateTime DateTimeServer;
		///<summary>MinValue when the time server gave no valid reply.</summary>
		public DateTime DateTimeNtp=DateTime.MinValue;
	}

	///<summary>The set button's own measurement and what it may do with it (TimeSyncCheck.PrepareManualSet). The clock is set from this measurement
	///only (TimeSyncCheck.TrySetManual), never from the window's last one.</summary>
	public class TimeSyncManualSet {
		///<summary>The measurement taken when the button was clicked.</summary>
		public TimeSyncMeasurement TimeSyncMeasurement;
		///<summary>GetManualSetOffer on this measurement's reply.</summary>
		public TimeSetOffer TimeSetOffer;
		///<summary>The confirmation, with this measurement's server and offset. "" when the offer does not hold.</summary>
		public string Question="";
	}
}
