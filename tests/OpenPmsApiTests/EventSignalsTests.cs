// READS-SIGNALS (docs/port-notes/READS-SIGNALS.md): what the windows are told in place of the refresh signals of the database: by a list that came anew, by the events of rows, and the messages behind the
// lights, also while the event stream is away. Without the service and without a database, so a signal that is still written fails. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class EventSignalsTests {
		private sealed class Rig:IDisposable {
			public readonly TimersClock Clock=new TimersClock();
			public readonly ListsStandIn StandIn=new ListsStandIn();
			public readonly ListsInMemory Lists;
			public readonly EventSignals EventSignals;
			public bool IsAway;
			///<summary>What was told, a line for each time.</summary>
			private readonly List<string> _listTold=new List<string>();
			private readonly ApiEventStream _apiEventStream;

			public Rig() {
				StandIn.Add("Defs",false,"definition.*");
				StandIn.Add("Sites",false,"site.*");
				StandIn.Add("Prefs",false,"preference.*");
				StandIn.Add("PrefsOfJobs",false,"preference.*");
				Lists=StandIn.SwitchOn();
				_apiEventStream=new ApiEventStream((x,y) => throw new InvalidOperationException(),Clock,isPosition:true,x => { });
				EventSignals=new EventSignals(Lists,_apiEventStream,Clock,ReadMessages,x => Tell(string.Join(",",x.Select(y => y.IType+(y.FKey==0 ? "" : " "+y.FKeyType+" "+y.FKey)))),
					(x,isAll) => Tell((isAll ? "all lights " : "lights ")+string.Join(",",x.Select(y => y.SigMessageNum))),x => { });
				EventSignals.Start();
				Lists.Load(StandIn.Kinds.Keys,isAgain:false,isBackground:false);
			}

			private List<SigMessage> ReadMessages(IReadOnlyList<long>? listNums) {
				if(IsAway) {
					throw new ApiException("listSigMessages",503,"unavailable","","Synthetic");
				}
				return (listNums??new long[] { 1,2 }).Select(x => new SigMessage { SigMessageNum=x }).ToList();
			}

			private void Tell(string line) {
				lock(_listTold) {
					_listTold.Add(line);
				}
			}

			public void Happens(string type,long? key=null,long? patNum=null) {
				EventSignals.Hear(new ApiEventNews(ApiEventNewsKind.Event,new ApiEvent { EventNum=1,Type=type,Key=key,PatNum=patNum },"series1"));
			}

			///<summary>What was told until now, once nothing more comes; the order between two times that were under way together is not fixed.</summary>
			public string Take(int countAtLeast=1) {
				SpinWait.SpinUntil(() => {
					lock(_listTold) {
						return _listTold.Count>=countAtLeast;
					}
				},TimeSpan.FromSeconds(countAtLeast==0 ? 0 : 10));
				Thread.Sleep(50);
				lock(_listTold) {
					string told=string.Join(" | ",_listTold.OrderBy(x => x,StringComparer.Ordinal));
					_listTold.Clear();
					return told;
				}
			}

			public void Dispose() {
				EventSignals.Dispose();
				_apiEventStream.Dispose();
				ListsStandIn.SwitchOff();
			}
		}

		///<summary>Every list in memory belongs to a kind of signal, so whatever comes anew is drawn.</summary>
		[TestMethod]
		public void EveryList_IsASignal() {
			string[] arrayNone=ListsStandIn.GetNamesAll().Append(ListsInMemory.PREFS_OF_JOBS).Where(x => EventSignals.FromLists(new[] { x }).Count==0).ToArray();
			//Accounts has its own subscription; the others are used without being drawn and never had a signal.
			string[] arrayWithout={ "Accounts","AutomationConditions","CanadianNetworks","Counties","LanguageForeigns","PhoneNumbers","UpdateHistories" };
			Assert.AreEqual("",string.Join(",",arrayNone.Except(arrayWithout)));
		}

		[TestMethod]
		public void AListThatCameAnew_IsToldAsItsSignal_ButNotToTheOneWhoSavedIt() {
			using Rig rig=new Rig();
			Assert.AreEqual("",rig.Take(0),"Loaded for the first time: nothing was shown of it before.");
			rig.StandIn.Set("Sites",new Site { SiteNum=1,Description="North" });
			rig.Lists.Load(new[] { "Sites" },isAgain:false,isBackground:true);
			Assert.AreEqual("Sites",rig.Take());
			rig.StandIn.Set("Defs",new Def { DefNum=1 });
			rig.EventSignals.RunOwn(() => rig.Lists.Load(new[] { "Defs" },isAgain:false,isBackground:false));
			Assert.AreEqual("",rig.Take(0));
			rig.StandIn.Set("PrefsOfJobs",new Pref { PrefNum=1,PrefName="AgingBeginDateTime",ValueString="" });
			rig.Lists.Load(new[] { "Prefs" },isAgain:false,isBackground:true);
			Assert.AreEqual("Prefs",rig.Take());
		}

		[TestMethod]
		public void AnEventOfARow_IsToldAsItsSignal() {
			using Rig rig=new Rig();
			foreach((string type,string told) in new[] { ("schedule.changed","Schedules"),("scheduleop.created","Schedules"),("emailmessage.updated","EmailMessages"),("frontdesk.kiosk.updated","Kiosk"),
				("appointment.deleted","Appointment") })
			{
				rig.Happens(type);
				Assert.AreEqual(told,rig.Take(),type);
			}
			rig.Happens("appointment.updated",key:8,patNum:5);
			Assert.AreEqual("Appointment PatNum 5",rig.Take());
			rig.Happens("appointmentrule.updated");
			rig.Happens("payment.created",key:3,patNum:5);
			Assert.AreEqual("",rig.Take(0));
		}

		[TestMethod]
		public void AMessage_IsReadAndShown_AndAllOfThem_WhenEventsWereLost() {
			using Rig rig=new Rig();
			rig.Happens("sigmessage.created",key:7);
			Assert.AreEqual("lights 7",rig.Take());
			rig.EventSignals.Hear(new ApiEventNews(ApiEventNewsKind.Lost));
			Assert.AreEqual("Appointment,Schedules,EmailMessages,Kiosk | all lights 1,2",rig.Take(2));
		}

		///<summary>The stream is not open here: once a minute, not at each tick. What could not be read is owed.</summary>
		[TestMethod]
		public void WithoutTheStream_TheLightsAreAskedForOnceAMinute() {
			using Rig rig=new Rig();
			rig.EventSignals.Tick();
			Assert.AreEqual("all lights 1,2",rig.Take());
			rig.Clock.Advance(TimeSpan.FromSeconds(59));
			rig.EventSignals.Tick();
			Assert.AreEqual("",rig.Take(0));
			rig.IsAway=true;
			rig.Happens("sigmessage.created",key:7);
			Assert.AreEqual("",rig.Take(0));
			rig.IsAway=false;
			rig.Clock.Advance(TimeSpan.FromSeconds(1));
			rig.EventSignals.Tick();
			Assert.AreEqual("all lights 1,2",rig.Take());
		}

		[TestMethod]
		public void AfterTheSignIn_NothingIsTold() {
			using Rig rig=new Rig();
			rig.EventSignals.Dispose();
			rig.Happens("schedule.changed");
			rig.EventSignals.Tick();
			rig.StandIn.Set("Sites",new Site { SiteNum=1,Description="North" });
			rig.Lists.Load(new[] { "Sites" },isAgain:false,isBackground:true);
			Assert.AreEqual("",rig.Take(0));
		}

		///<summary>No database exists here: a signal that is written throws.</summary>
		[TestMethod]
		public void NoSignalIsWritten() {
			using Rig rig=new Rig();
			Assert.AreEqual(0,Signalods.SetInvalid(InvalidType.Task,KeyType.Task,5));
			Signalods.SetInvalid(InvalidType.Defs,InvalidType.BillingList);
			Signalods.SetInvalidNoCache(InvalidType.Prefs);
			Assert.AreEqual("",rig.Take(0));
		}
	}
}
