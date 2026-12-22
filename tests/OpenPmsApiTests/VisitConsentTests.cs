// SCRIBE-8 (docs/specs/scribe-orders-documents-visits.md, section 3): nobody is recorded who has not agreed. The settings from the catalog, the patient's
// answer in every order and from a hostile or silent API, what is checked before anything is recorded, and the question to the patient. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class VisitConsentTests {
		#region Settings
		private static void SetCatalog(VisitRig visitRig,JsonNode? version,Dictionary<string,JsonNode?> dictValues) {
			FakeSettingsApi fakeSettingsApi=visitRig.Rig.Server.Settings;
			foreach(KeyValuePair<string,JsonNode?> keyValuePair in dictValues) {
				fakeSettingsApi.AddEntry(new SystemSetting { Part="Speech",Key=keyValuePair.Key,Kind="Setting",Type="Text",Label=keyValuePair.Key },keyValuePair.Value);
			}
			fakeSettingsApi.AddEntry(new SystemSetting { Part="Speech",Key="Speech.Ambient.ConsentVersion",Kind="Derived",Type="Integer",Label="Consent version",
				Value=JsonSerializer.SerializeToElement(version) });
		}

		private static Dictionary<string,JsonNode?> MakeValues() {
			return new Dictionary<string,JsonNode?> { ["Speech.DraftsEnabled"]=true,["Speech.Ambient.Enabled"]=true,["Speech.Ambient.AppointmentTypes"]=new JsonArray(5,8),
				["Speech.Ambient.ConsentText"]="May we record?\nYes or no.",["Speech.Ambient.Announcement"]="This is recorded.",["Speech.Ambient.ResumeLine"]="Again.",
				["Speech.Ambient.MaxMinutes"]=45 };
		}

		[TestMethod]
		public void Settings_AreReadFromTheCatalog_WithTheTextsVersion() {
			using VisitRig visitRig=new VisitRig();
			SetCatalog(visitRig,4,MakeValues());
			VisitSettings visitSettings=VisitSettings.Read(() => visitRig.Rig.Session,new ApiETags());
			Assert.IsTrue(visitSettings.IsServed && visitSettings.IsOn && visitSettings.AreDraftsOn);
			Assert.AreEqual(4,visitSettings.ConsentVersion,"The API counts it: it comes with the entries, not with the values.");
			Assert.AreEqual("May we record?\r\nYes or no.",visitSettings.ConsentText);
			Assert.AreEqual("This is recorded.",visitSettings.Announcement);
			Assert.AreEqual("Again.",visitSettings.ResumeLine);
			Assert.AreEqual(45,visitSettings.MaxMinutes);
			Assert.IsTrue(visitSettings.IsOffered(5) && visitSettings.IsOffered(8));
			Assert.IsFalse(visitSettings.IsOffered(6) || visitSettings.IsOffered(0));
			//The entries before the text: an answer to a text changed in between is refused, never kept as one to the new text.
			List<string> listPaths=visitRig.Rig.Server.GetRequests().Select(x => x.PathAndQuery).Where(x => x.Contains("/settings/")).ToList();
			Assert.IsTrue(listPaths.FindIndex(x => x.Contains("catalog",StringComparison.OrdinalIgnoreCase))<listPaths.FindIndex(x => x.Contains("values")));
			visitRig.Rig.Fake.HasConsents=false;
			Assert.IsFalse(VisitSettings.Read(() => visitRig.Rig.Session,new ApiETags()).IsOffered(5),"An API without the consent record.");
			visitRig.Rig.Fake.IsPartEnabled=false;
			Assert.AreSame(VisitSettings.Off,VisitSettings.Read(() => visitRig.Rig.Session,new ApiETags()));
		}

		[TestMethod]
		public void Settings_OfTheWrongTypeOrOverTheirBounds_AreNotSet() {
			SystemCapabilities systemCapabilities=new SystemCapabilities();
			new FakeSpeechApi().AddToCapabilities(systemCapabilities);
			VisitSettings visitSettings=VisitSettings.FromValues(systemCapabilities,new JsonObject { ["Speech.Ambient.Enabled"]="true",
				["Speech.Ambient.AppointmentTypes"]=new JsonArray("5",-1L,0L,JsonNode.Parse("{}"),null),["Speech.Ambient.ConsentText"]=new string('a',4001),
				["Speech.Ambient.Announcement"]=7,["Speech.Ambient.ResumeLine"]="  ",["Speech.Ambient.MaxMinutes"]=91 });
			Assert.IsFalse(visitSettings.IsOn);
			Assert.AreEqual("",visitSettings.ConsentText);
			Assert.AreEqual("",visitSettings.Announcement);
			Assert.AreEqual("We're recording again.",visitSettings.ResumeLine);
			Assert.AreEqual(60,visitSettings.MaxMinutes);
			Assert.AreEqual(0,visitSettings.ConsentVersion);
			//The setup read at sign-in says where Record Visit is shown.
			Assert.AreEqual((120d,60d),(visitSettings.AgreeWithin.TotalSeconds,visitSettings.OtherPatientWithin.TotalSeconds),"An API without the two waits.");
			foreach((JsonNode? agree,JsonNode? other,double agreeExpected,double otherExpected) in new (JsonNode?,JsonNode?,double,double)[] { (30,10,30,10),(600,600,600,600),
				(29,9,120,60),(601,601,120,60),("45",null,120,60) })
			{
				VisitSettings visitSettingsWaits=VisitSettings.FromValues(systemCapabilities,new JsonObject { ["Speech.Ambient.AgreeSeconds"]=agree,["Speech.Ambient.OtherPatientSeconds"]=other });
				Assert.AreEqual((agreeExpected,otherExpected),(visitSettingsWaits.AgreeWithin.TotalSeconds,visitSettingsWaits.OtherPatientWithin.TotalSeconds));
			}
			SpeechSetup speechSetup=SpeechSetup.FromValues(systemCapabilities,new JsonObject { ["Speech.Ambient.Enabled"]=true,
				["Speech.Ambient.AppointmentTypes"]=new JsonArray(5L) });
			Assert.IsTrue(speechSetup.Visits.IsOffered(5));
			Assert.IsFalse(SpeechSetup.FromValues(systemCapabilities,new JsonObject()).Visits.IsOffered(5),"Off is the default.");
		}
		#endregion Settings

		#region The answer in force
		private static SpeechConsent Answer(long consentNum,bool isAgreed,int version,long patNum=12) {
			return new SpeechConsent { ConsentNum=consentNum,PatNum=patNum,Agreed=isAgreed,ConsentTextVersion=version,UserNum=9,
				DateTimeRecorded=new DateTimeOffset(2026,12,21,17,41,0,TimeSpan.Zero) };
		}

		[TestMethod]
		public void AnswerInForce_InEveryOrder() {
			VisitConsentState Get(int version,params SpeechConsent[] arrayConsents) {
				return VisitConsent.FromAnswers(arrayConsents,12,version).State;
			}
			Assert.AreEqual(VisitConsentState.Missing,Get(3));
			Assert.AreEqual(VisitConsentState.Agreed,Get(3,Answer(1,true,3)));
			Assert.AreEqual(VisitConsentState.TextChanged,Get(4,Answer(1,true,3)));
			Assert.AreEqual(VisitConsentState.TextChanged,Get(3,Answer(1,true,4)),"Any other text is another text.");
			Assert.AreEqual(VisitConsentState.TextChanged,Get(0,Answer(1,true,0)),"No agreement is for a text nobody knows.");
			Assert.AreEqual(VisitConsentState.Declined,Get(3,Answer(1,false,3)));
			Assert.AreEqual(VisitConsentState.Declined,Get(4,Answer(1,false,3)),"A decline stands though the text changed.");
			Assert.AreEqual(VisitConsentState.Declined,Get(3,Answer(2,false,3),Answer(1,true,3)));
			Assert.AreEqual(VisitConsentState.Agreed,Get(3,Answer(2,true,3),Answer(1,false,3)));
			Assert.AreEqual(VisitConsentState.Declined,Get(3,Answer(1,true,3),Answer(2,false,3)),"The newest counts, in whatever order they come.");
			//Not an answer of this patient's: none of them counts.
			Assert.AreEqual(VisitConsentState.Unreachable,Get(3,Answer(2,true,3,patNum:13),Answer(1,true,3)));
			Assert.AreEqual(VisitConsentState.Unreachable,Get(3,Answer(0,true,3)));
			Assert.AreEqual(VisitConsentState.Unreachable,Get(3,new SpeechConsent[] { null! }));
		}

		[TestMethod]
		public void AnswerInForce_InOneLine() {
			CultureInfo us=CultureInfo.GetCultureInfo("en-US");
			string Line(int version,params SpeechConsent[] arrayConsents) {
				return VisitConsent.FromAnswers(arrayConsents,12,version).GetLine("Jane",us,TimeZoneInfo.Utc).Replace('\u202f',' ');
			}
			Assert.AreEqual("Recording visits: not asked yet",Line(3));
			Assert.AreEqual("Recording visits: agreed, 12/21/2026 5:41 PM, asked by Jane",Line(3,Answer(1,true,3)));
			Assert.AreEqual("Recording visits: agreed to an earlier text, 12/21/2026 5:41 PM, asked by Jane",Line(4,Answer(1,true,3)));
			Assert.AreEqual("Recording visits: declined, 12/21/2026 5:41 PM, asked by Jane",Line(3,Answer(1,false,3)));
		}

		[TestMethod]
		public void HostileAnswers_AreNoAgreement() {
			foreach(object answer in new object[] {
				new SpeechConsentList { Items=new List<SpeechConsent> { Answer(1,true,VisitRig.ConsentVersion,patNum:VisitRig.PatNumOther) } },
				new { Items=new[] { new { PatNum=12,Agreed="yes" } } },
				new { Items="agreed" },
				new { Agreed=true },
			}) {
				using VisitRig visitRig=new VisitRig();
				visitRig.Rig.Fake.FuncConsentsAnswer=() => answer;
				VisitRecordingFlow flow=visitRig.MakeFlow();
				flow.Start("");
				Assert.AreEqual(VisitFlowState.Refused,flow.State);
				Assert.AreEqual(0,visitRig.Rig.ListRecorders.Count);
			}
		}
		#endregion The answer in force

		#region Before it records
		[TestMethod]
		public void WhatMustBeSo_BeforeAnythingIsRecorded() {
			void Check(string expected,Action<VisitRig> action,Action<VisitFlowOptions>? actionOptions=null) {
				using VisitRig visitRig=new VisitRig();
				action(visitRig);
				VisitFlowOptions visitFlowOptions=visitRig.MakeOptions();
				actionOptions?.Invoke(visitFlowOptions);
				VisitRecordingFlow flow=visitRig.MakeFlow(visitFlowOptions);
				flow.Start("");
				Assert.AreEqual(VisitFlowState.Refused,flow.State,expected);
				StringAssert.Contains(flow.Problem,expected);
				Assert.AreEqual(flow.Problem,flow.StatusText);
				Assert.IsFalse(flow.Indicator.IsShown || flow.HasMicrophone);
				Assert.AreEqual(0,visitRig.Rig.ListRecorders.Count,"No microphone was opened: "+expected);
				visitRig.AssertNothingKept(expected);
				Assert.IsTrue(flow.Close());
				Assert.AreEqual(VisitFlowEnd.NotStarted,flow.End);
			}
			Check(VisitTexts.NotServed,x => x.Settings=VisitSettings.Off);
			Check(VisitTexts.TurnedOff,x => x.Settings=VisitRig.MakeSettings(isOn:false));
			Check(VisitTexts.NoConsentText,x => x.Settings=VisitRig.MakeSettings(consentText:""));
			Check(VisitTexts.NoConsentText,x => x.Settings=VisitRig.MakeSettings(consentVersion:0));
			Check(VisitTexts.NoAnnouncement,x => x.Settings=VisitRig.MakeSettings(announcement:""));
			Check(VisitTexts.DraftsOff,x => x.Settings=VisitRig.MakeSettings(areDraftsOn:false));
			Check(VisitTexts.TypeNotOffered,x => x.SetAppointment(typeNum:6));
			Check(VisitTexts.TypeNotOffered,x => x.SetAppointment(typeNum:0));
			Check(VisitTexts.AppointmentGone,x => x.DictAppointments.Clear());
			Check(VisitTexts.AppointmentGone,x => x.SetAppointment(patNum:VisitRig.PatNumOther));
			Check(VisitTexts.AppointmentComplete,x => x.SetAppointment(ApptStatus.Complete));
			Check(VisitTexts.AppointmentNotToday,x => x.SetAppointment(daysFromToday:-1));
			Check(VisitTexts.AppointmentNotToday,x => x.SetAppointment(daysFromToday:1));
			Check(VisitTexts.AppointmentNotToday,x => x.SetAppointment(ApptStatus.Broken));
			Check(VisitTexts.AppointmentNotToday,x => x.SetAppointment(ApptStatus.Planned));
			Check(VisitTexts.CheckFailed,x => x.IsDatabaseDown=true);
			Check(VisitTexts.DiskFull,x => x.BytesFree=VisitRules.MinBytesFree-1);
			Check(DictationTexts.FinishFirst,x => x.OtherRecording=DictationTexts.FinishFirst);
			Check(VisitTexts.OtherPatientOpen,x => { },x => x.PatNumSelected=VisitRig.PatNumOther);
			Check(VisitTexts.SettingsNotRead,x => x.FuncReadSettings=() => throw new ApiException("getSettingValues",0,"","","No answer."));
			Check("Nothing is recorded",x => x.Rig.Fake.HashSetDown.Add("consents"));
			Check("declined to be recorded",x => x.Rig.Fake.AddConsent(VisitRig.PatNum,false,VisitRig.ConsentVersion));
		}

		[TestMethod]
		public void NoPermissionNoApiOrNoFolder_NothingIsAsked() {
			using VisitRig visitRig=new VisitRig();
			foreach(SpeechSetup speechSetup in new[] { SpeechSetup.FromValues(new SystemCapabilities(),new JsonObject()),
				SpeechSetup.Read(true,x => false,() => visitRig.Rig.Session,new ApiETags()),SpeechSetup.ForTests(visitRig.Rig.MakeFolder(),isAnswering:false) }) {
				visitRig.Rig.Fake.ListCalls.Clear();
				VisitRecordingFlow flow=visitRig.MakeFlow(visitRig.MakeOptions(speechSetup:speechSetup));
				flow.Start("");
				Assert.AreEqual(VisitFlowState.Refused,flow.State);
				Assert.AreEqual(SpeechEntry.GetUnavailableText(speechSetup),flow.Problem);
				Assert.AreEqual(0,visitRig.Rig.Fake.ListCalls.Count);
			}
		}

		[TestMethod]
		public void NearlyFull_AndNotKnown_TheDiskIsNoReason() {
			foreach(long bytesFree in new[] { VisitRules.MinBytesFree,-1 }) {
				using VisitRig visitRig=new VisitRig { BytesFree=bytesFree };
				visitRig.MakeAnnouncing().Dispose();
			}
			using VisitRig visitRigReal=new VisitRig();
			Assert.IsTrue(VisitOutbox.GetBytesFree(visitRigReal.Rig.FolderTemp)>0);
			Assert.AreEqual(-1,VisitOutbox.GetBytesFree(@"\\server.example.com\share\visits"));
		}

		[TestMethod]
		public void RecordVisit_IsOfferedForTodaysAppointmentOfAChosenType() {
			using VisitRig visitRig=new VisitRig();
			bool IsOffered(ApptStatus apptStatus=ApptStatus.Scheduled,int days=0,long typeNum=VisitRig.TypeNum,long patNum=VisitRig.PatNum) {
				Appointment appointment=new Appointment { AptNum=VisitRig.AptNum,PatNum=patNum,AppointmentTypeNum=typeNum,AptStatus=apptStatus,
					AptDateTime=visitRig.Today.AddDays(days).AddHours(8) };
				return VisitRules.IsOffered(visitRig.Settings,VisitAppointment.From(appointment),VisitRig.PatNum,visitRig.Today);
			}
			Assert.IsTrue(IsOffered());
			Assert.IsFalse(IsOffered(ApptStatus.Complete) || IsOffered(days:1) || IsOffered(typeNum:6) || IsOffered(patNum:VisitRig.PatNumOther));
			Assert.IsFalse(VisitRules.IsOffered(visitRig.Settings,VisitAppointment.From(null),VisitRig.PatNum,visitRig.Today));
		}

		[TestMethod]
		public void AfterARefusal_RetryChecksAgain() {
			using VisitRig visitRig=new VisitRig { OtherRecording=DictationTexts.FinishFirst };
			VisitRecordingFlow flow=visitRig.MakeFlow();
			flow.Start("device-1");
			Assert.AreEqual(VisitActions.Retry | VisitActions.Close,flow.Actions);
			visitRig.OtherRecording="";
			flow.Retry();
			Assert.AreEqual(VisitFlowState.Announcing,flow.State);
			Assert.AreEqual("device-1",visitRig.Rig.Recorder.DeviceId);
			flow.Dispose();
		}

		[TestMethod]
		public void MicrophoneThatDoesNotStart_LeavesNothing() {
			using VisitRig visitRig=new VisitRig();
			visitRig.Rig.StartProblem="The microphone is in use.";
			VisitRecordingFlow flow=visitRig.MakeFlow();
			flow.Start("");
			Assert.AreEqual(VisitFlowState.Refused,flow.State);
			Assert.AreEqual("The microphone is in use.",flow.Problem);
			visitRig.AssertNothingKept();
			flow=visitRig.MakeFlow(visitRig.MakeOptions(funcRecorder:() => throw new InvalidOperationException()));
			flow.Start("");
			Assert.AreEqual(VisitTexts.FileFailed,flow.Problem);
			visitRig.AssertNothingKept();
		}

		[TestMethod]
		public void AnotherPatientOpened_OrTheWindowClosed_WhileTheMicrophoneOpens_NothingIsRecorded() {
			foreach(bool isClosed in new[] { true,false }) {
				using VisitRig visitRig=new VisitRig();
				VisitRecordingFlow flow=visitRig.MakeFlow();
				visitRig.Rig.ActionRecorderMade=x => visitRig.Rig.OnUi(() => {
					Assert.AreEqual(VisitFlowState.Opening,flow.State);
					if(isClosed) {
						Assert.IsTrue(flow.Close());
					}
					else {
						flow.SelectPatient(VisitRig.PatNumOther);
					}
				});
				flow.Start("");
				Assert.AreEqual(isClosed ? VisitFlowState.Closed : VisitFlowState.Refused,flow.State);
				Assert.IsFalse(visitRig.Rig.Recorder.IsRecording);
				Assert.IsTrue(visitRig.Rig.Recorder.IsDisposed);
				visitRig.AssertNothingKept();
			}
		}
		#endregion Before it records

		#region The question to the patient
		[TestMethod]
		public void NeverAsked_TheTextIsShown_AndAgreedStartsIt() {
			using VisitRig visitRig=new VisitRig(isAgreed:false);
			VisitRecordingFlow flow=visitRig.MakeFlow();
			flow.Start("");
			Assert.AreEqual(VisitFlowState.Consent,flow.State);
			Assert.AreEqual(VisitRig.ConsentText,flow.ConsentText);
			Assert.AreEqual(VisitTexts.AskConsent,flow.StatusText);
			Assert.AreEqual(0,visitRig.Rig.ListRecorders.Count,"Nothing is recorded while they are asked.");
			flow.AnswerConsent(VisitConsentAnswer.Agreed);
			Assert.AreEqual(VisitFlowState.Announcing,flow.State,flow.StatusText);
			SpeechConsent speechConsent=visitRig.Rig.Fake.ListConsents.Single();
			Assert.IsTrue(speechConsent.Agreed);
			Assert.AreEqual(VisitRig.ConsentVersion,speechConsent.ConsentTextVersion);
			Assert.AreEqual(DictationRig.UserNum,speechConsent.UserNum,"Who asked.");
			flow.Dispose();
			//Asked once: the next recording goes straight to the announcement.
			visitRig.MakeAnnouncing().Dispose();
			Assert.AreEqual(1,visitRig.Rig.Fake.ListConsents.Count);
		}

		[TestMethod]
		public void Declined_IsRecorded_AndNothingIsOfferedUntilANewAnswer() {
			using VisitRig visitRig=new VisitRig(isAgreed:false);
			VisitRecordingFlow flow=visitRig.MakeFlow();
			flow.Start("");
			flow.AnswerConsent(VisitConsentAnswer.Declined);
			Assert.AreEqual(VisitFlowEnd.PatientDeclined,flow.End);
			Assert.IsFalse(visitRig.Rig.Fake.ListConsents.Single().Agreed);
			//The text changes: a decline stands all the same, and nobody is asked again by the program.
			visitRig.Rig.Fake.ConsentVersion=4;
			visitRig.Settings=VisitRig.MakeSettings(consentVersion:4);
			flow=visitRig.MakeFlow();
			flow.Start("");
			Assert.AreEqual(VisitFlowState.Refused,flow.State);
			StringAssert.Contains(flow.Problem,VisitTexts.AskNewAnswer);
			//A new answer, recorded in Medical.
			VisitConsent visitConsent=new VisitConsents(visitRig.Rig.Client,visitRig.Rig.ListLog.Add).Record(VisitRig.PatNum,true,4,out bool isTextChanged);
			Assert.IsFalse(isTextChanged);
			Assert.AreEqual(VisitConsentState.Agreed,visitConsent.State);
			flow.Retry();
			Assert.AreEqual(VisitFlowState.Announcing,flow.State);
			flow.Dispose();
			visitRig.AssertNothingKept();
		}

		[TestMethod]
		public void NotNow_RecordsNothing_NotEvenAnAnswer() {
			foreach(bool isClosed in new[] { true,false }) {
				using VisitRig visitRig=new VisitRig(isAgreed:false);
				VisitRecordingFlow flow=visitRig.MakeFlow();
				flow.Start("");
				if(isClosed) {
					Assert.IsTrue(flow.Close());
				}
				else {
					flow.AnswerConsent(VisitConsentAnswer.NotNow);
				}
				Assert.AreEqual(VisitFlowEnd.NotStarted,flow.End);
				Assert.AreEqual(0,visitRig.Rig.Fake.ListConsents.Count);
				Assert.AreEqual(0,visitRig.Rig.ListRecorders.Count);
				visitRig.AssertNothingKept();
			}
		}

		[TestMethod]
		public void AgreedToAnEarlierText_TheyAreAskedAgain() {
			using VisitRig visitRig=new VisitRig();
			visitRig.Rig.Fake.ConsentVersion=4;
			visitRig.Settings=VisitRig.MakeSettings(consentText:"A new text.",consentVersion:4);
			VisitRecordingFlow flow=visitRig.MakeFlow();
			flow.Start("");
			Assert.AreEqual(VisitFlowState.Consent,flow.State);
			Assert.AreEqual("A new text.",flow.ConsentText);
			Assert.AreEqual(VisitTexts.AskConsentAgain,flow.StatusText);
			flow.AnswerConsent(VisitConsentAnswer.Agreed);
			Assert.AreEqual(VisitFlowState.Announcing,flow.State);
			Assert.AreEqual(4,visitRig.Rig.Fake.ListConsents.Last().ConsentTextVersion);
			flow.Dispose();
		}

		[TestMethod]
		public void TextChangedWhileTheyRead_NothingIsRecorded_AndTheNewOneIsShown() {
			foreach(VisitConsentAnswer visitConsentAnswer in new[] { VisitConsentAnswer.Agreed,VisitConsentAnswer.Declined }) {
				using VisitRig visitRig=new VisitRig(isAgreed:false);
				VisitRecordingFlow flow=visitRig.MakeFlow();
				flow.Start("");
				visitRig.Rig.Fake.ConsentVersion=4;
				visitRig.Settings=VisitRig.MakeSettings(consentText:"A new text.",consentVersion:4);
				flow.AnswerConsent(visitConsentAnswer);
				Assert.AreEqual(VisitFlowState.Consent,flow.State);
				Assert.AreEqual("A new text.",flow.ConsentText);
				Assert.AreEqual(VisitTexts.ConsentTextChanged,flow.StatusText);
				Assert.AreEqual(0,visitRig.Rig.Fake.ListConsents.Count);
				Assert.AreEqual(0,visitRig.Rig.ListRecorders.Count);
				flow.AnswerConsent(visitConsentAnswer);
				Assert.AreEqual(4,visitRig.Rig.Fake.ListConsents.Single().ConsentTextVersion);
				Assert.AreEqual(visitConsentAnswer==VisitConsentAnswer.Agreed ? VisitFlowState.Announcing : VisitFlowState.Closed,flow.State);
				flow.Dispose();
			}
		}

		[TestMethod]
		public void AnswerThatIsNotSaved_IsNoAgreement() {
			using VisitRig visitRig=new VisitRig(isAgreed:false);
			VisitRecordingFlow flow=visitRig.MakeFlow();
			flow.Start("");
			visitRig.Rig.Fake.HashSetDown.Add("recordconsent");
			flow.AnswerConsent(VisitConsentAnswer.Agreed);
			Assert.AreEqual(VisitFlowState.Consent,flow.State);
			StringAssert.Contains(flow.StatusText,"Nothing is recorded");
			Assert.AreEqual(0,visitRig.Rig.ListRecorders.Count);
			//Saved, but then the API is gone before the answer is read back.
			visitRig.Rig.Fake.HashSetDown.Clear();
			visitRig.Rig.Fake.HashSetDown.Add("consents");
			flow.AnswerConsent(VisitConsentAnswer.Agreed);
			Assert.AreEqual(VisitFlowState.Refused,flow.State);
			Assert.AreEqual(0,visitRig.Rig.ListRecorders.Count);
			visitRig.Rig.Fake.HashSetDown.Clear();
			flow.Retry();
			Assert.AreEqual(VisitFlowState.Announcing,flow.State);
			flow.Dispose();
		}

		[TestMethod]
		public void WhileAnAnswerIsSaved_NoOtherIsTaken_AndClosingRecordsNoVisit() {
			using VisitRig visitRig=new VisitRig(isAgreed:false);
			VisitRecordingFlow flow=visitRig.MakeFlow();
			flow.Start("");
			visitRig.Rig.IsHeld=true;
			flow.AnswerConsent(VisitConsentAnswer.Agreed);
			Assert.IsTrue(flow.IsBusy);
			Assert.AreEqual(VisitActions.Close,flow.Actions);
			flow.AnswerConsent(VisitConsentAnswer.Declined);
			Assert.AreEqual(1,visitRig.Rig.QueueHeld.Count);
			Assert.IsTrue(flow.Close());
			visitRig.Rig.RunBackground();
			Assert.IsTrue(visitRig.Rig.Fake.ListConsents.Single().Agreed,"What the patient said is kept.");
			Assert.AreEqual(VisitFlowState.Closed,flow.State);
			Assert.AreEqual(0,visitRig.Rig.ListRecorders.Count);
		}

		[TestMethod]
		public void SessionIdlePastItsTimeOut_TheNextCallOpensOne() {
			using VisitRig visitRig=new VisitRig();
			int count=0;
			visitRig.FuncReadSettings=() => ++count==1 ? throw new ApiException("getCapabilities",401,"session_timed_out","",ApiSession.MessageTimedOut) : visitRig.Settings;
			visitRig.MakeAnnouncing().Dispose();
			Assert.AreEqual(2,count);
		}
		#endregion The question to the patient
	}
}
