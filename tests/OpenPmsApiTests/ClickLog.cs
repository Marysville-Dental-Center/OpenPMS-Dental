// CLICKS (docs/port-notes/CLICKS.md): what each click asks the OpenPMS API for, with every area on: which requests, how many wait for one another, who asks, and which of them the window's thread waits for.
// Off unless OPMS_CLICKS_OUT names a file. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using System.Windows.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenPmsApi.Tests {
	[TestClass]
	public static class ClickLog {
		public static readonly string PathOut=Environment.GetEnvironmentVariable("OPMS_CLICKS_OUT")??"";
		///<summary>What each answer waits, so that the order of the requests shows.</summary>
		public const int MsAnswer=5;
		private const int FRAMES_TOLD=14;
		private static readonly object _lock=new object();
		private static readonly List<Entry> _listEntries=new List<Entry>();
		private static long _timestampStart;
		private static ActivityListener? _activityListener;

		private sealed class Entry {
			public Activity? Activity;
			public string Text="";
			public double MsStart;
			public double MsEnd;
			public string Thread="";
			public string Callers="";
			public string Status="";
		}

		public static bool IsOn => PathOut!="";

		private static double GetMs() {
			return Stopwatch.GetElapsedTime(_timestampStart).TotalMilliseconds;
		}

		[GlobalTestInitialize]
		public static void Begin(TestContext testContext) {
			if(!IsOn) {
				return;
			}
			lock(_lock) {
				_listEntries.Clear();
				_timestampStart=Stopwatch.GetTimestamp();
			}
			if(_activityListener==null) {
				AppContext.SetSwitch("System.Net.Http.DisableUriRedaction",true);//else what follows the ? is left out
				_activityListener=new ActivityListener { ShouldListenTo=x => x.Name=="System.Net.Http",Sample=(ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
					ActivityStarted=Start,ActivityStopped=Stop };
				ActivitySource.AddActivityListener(_activityListener);
			}
		}

		private static void Start(Activity activity) {
			//On the thread that asks, before the request goes out.
			List<string> listFrames=new StackTrace(1,fNeedFileInfo:false).GetFrames().Select(x => x.GetMethod()).Where(x => x?.DeclaringType!=null).Select(x => {
				Type type=x!.DeclaringType!;
				while(type.DeclaringType!=null) {//a lambda or a state machine: whose it is
					type=type.DeclaringType;
				}
				return (type.Namespace??"")+"|"+type.Name+"."+x.Name;
			}).ToList();
			bool isSync=listFrames.Any(x => x.EndsWith("|HttpClient.Send",StringComparison.Ordinal));
			bool isWindow=SynchronizationContext.Current is WindowsFormsSynchronizationContext || SynchronizationContext.Current is DispatcherSynchronizationContext;
			List<string> listOwn=listFrames.Where(x => x.StartsWith("OpenPmsDental",StringComparison.Ordinal) && !x.StartsWith("OpenPmsDentalBusiness.Api|Api",StringComparison.Ordinal)
				&& !x.StartsWith("OpenPmsDentalBusiness.Api.SetupLists|SetupListCalls",StringComparison.Ordinal) && !x.StartsWith("OpenPmsDentalBusiness.Api.Rows|ApiRow",StringComparison.Ordinal))
				.Select(x => x.Split('|')[1]).ToList();
			lock(_lock) {
				_listEntries.Add(new Entry { Activity=activity,MsStart=GetMs(),Thread=(isWindow ? "window" : "other")+(isSync ? " waits" : ""),Callers=string.Join(" < ",listOwn.Take(FRAMES_TOLD)) });
			}
		}

		private static void Stop(Activity activity) {
			lock(_lock) {
				Entry? entry=_listEntries.Find(x => x.Activity==activity);
				if(entry==null) {
					return;
				}
				entry.MsEnd=GetMs();
				string url=activity.GetTagItem("url.full") as string??activity.DisplayName;
				entry.Text=(activity.GetTagItem("http.request.method") as string??"")+" "+Uri.UnescapeDataString(url.Substring(Math.Max(0,url.IndexOf("/api/v1",StringComparison.Ordinal))));
				entry.Status=Convert.ToString(activity.GetTagItem("http.response.status_code"),CultureInfo.InvariantCulture)??"";
			}
		}

		///<summary>A test goes on to its next step, or looks at what was asked so far.</summary>
		public static void Mark() {
			if(IsOn) {
				lock(_lock) {
					_listEntries.Add(new Entry { Text="--",MsStart=GetMs() });
				}
			}
		}

		///<summary>The fixed wait of each answer. The system's timers are too coarse for it.</summary>
		public static void Wait() {
			if(!IsOn) {
				return;
			}
			long timestamp=Stopwatch.GetTimestamp();
			while(Stopwatch.GetElapsedTime(timestamp).TotalMilliseconds<MsAnswer) {
				Thread.Sleep(0);
			}
		}

		[GlobalTestCleanup]
		public static void End(TestContext testContext) {
			if(!IsOn) {
				return;
			}
			lock(_lock) {
				string outcome=testContext.CurrentTestOutcome.ToString()+(testContext.TestException==null ? "" : ": "+string.Join(" ",testContext.TestException.Message.Split('\r','\n')).Replace('\t',' '));
				string ToText(double ms) => ms.ToString("0.0",CultureInfo.InvariantCulture);
				File.AppendAllLines(PathOut,new[] { "TEST\t"+testContext.FullyQualifiedTestClassName+"."+testContext.TestName+"\t"+outcome.Substring(0,Math.Min(outcome.Length,400)) }
					.Concat(_listEntries.Select(x => string.Join("\t",new[] { ToText(x.MsStart),ToText(x.MsEnd),x.Thread,x.Status,x.Text,x.Callers }))));
			}
		}
	}
}
