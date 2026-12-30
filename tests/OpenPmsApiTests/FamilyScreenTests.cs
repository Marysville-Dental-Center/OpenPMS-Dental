// READS-S3 (docs/port-notes/READS-S3.md; docs/specs/api-reads.md, sections 4 and 15): one open screen that is one question (ApiScreen), with the Family module's: which reads are an opening of the patient's
// record, what an event and a save do, what comes when there is no answer; and what is made of the answer. Without a window and without a database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class FamilyScreenTests {
		private const FamilyModuleParts PARTS=FamilyModuleParts.PatientNote|FamilyModuleParts.Insurance|FamilyModuleParts.Recalls|FamilyModuleParts.SuperFamily|FamilyModuleParts.Clones|FamilyModuleParts.PopUps;

		///<summary>The kit's session, a clock of its own, and a queue in place of the window's thread.</summary>
		private sealed class FamilyRig:IDisposable {
			private readonly ConcurrentQueue<Action> _queueWindow=new ConcurrentQueue<Action>();
			private readonly PrefsFilled _prefsFilled=new PrefsFilled();
			public readonly PatientsKit Kit=new PatientsKit();
			public readonly FamilyPractice Practice;
			public readonly TimersClock Clock=new TimersClock();
			public readonly ApiEventStream Stream;
			public readonly ApiScreen<FamilyModuleQuestion,FamilyModuleData> Screen;
			public readonly List<string> ListDrawn=new List<string>();
			public Exception? ExceptionFailed;
			public Exception? ExceptionInDrawing;
			public long SignIn=1;

			public FamilyRig() {
				PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Utc,true);
				Practice=new FamilyPractice(Kit.Server);
				Stream=new ApiEventStream((x,y) => throw new InvalidOperationException(),Clock,isPosition:true,_ => { });
				Stream.History.NotePosition(new ApiEventPosition("s1",Practice.Num,DateTimeOffset.UnixEpoch),out _);
				Screen=new ApiScreen<FamilyModuleQuestion,FamilyModuleData>(new ApiScreenSurroundings { FuncGetStream=_ => System.Threading.Tasks.Task.FromResult(Stream),FuncGetSignIn=() => SignIn,
					FuncGetTimeZone=() => TimeZoneInfo.Utc,TimeProvider_=Clock,ActionInvoke=_queueWindow.Enqueue },"The Family module",(x,y) => new FamilyModuleData(x,y),x => {
						if(ExceptionInDrawing!=null) {
							throw ExceptionInDrawing;
						}
						ListDrawn.Add(x.LoadData.Pat.PatNum+" "+x.LoadData.Pat.City);
					},(x,ex) => ExceptionFailed=ex);
			}

			public void Ask(long patNum,bool isAnew=false) {
				Screen.Ask(new FamilyModuleQuestion(patNum,PARTS),isAnew);
			}

			public void RunWindow() {
				while(_queueWindow.TryDequeue(out Action? action)) {
					action();
				}
			}

			///<summary>Some seconds pass, with whatever is asked and drawn in them; as many more as the program needs until it has the answers (ScreenWaiting).</summary>
			public void Settle(int seconds=10) {
				for(int i=0;i<seconds;i++) {
					PassASecond();
				}
				ScreenWaiting.PassUntil(() => !ScreenWaiting.IsUnderWay<FamilyModuleData>(Screen.State,Screen.Question!=null,Screen.Saved),PassASecond,"an answer");
				RunWindow();
			}

			private void PassASecond() {
				for(int i=0;i<4;i++) {
					Thread.Sleep(3);
					ApiEventsFollowedTests.WaitUntil(() => !Practice.IsReading,"the reads");
					RunWindow();
				}
				Clock.Advance(TimeSpan.FromSeconds(1));
			}

			public void Open(long patNum) {
				Ask(patNum);
				Settle();
				Assert.AreEqual(ScreenLoadState.Shown,Screen.State,ExceptionFailed?.ToString()??"");
				ListDrawn.Clear();
				Kit.Server.ClearRequests();
			}

			///<summary>The patients asked for; "(again)" for a read that is no opening of the record. Forgets them.</summary>
			public string TakeAsked() {
				string asked=string.Join(" ",Kit.Server.GetRequests().Select(x => x.PathAndQuery.StartsWith(FamilyPractice.PATH,StringComparison.Ordinal)
					? x.PathAndQuery.Substring(FamilyPractice.PATH.Length).Split('?')[0]+(x.GetHeader("Openpms-Background")=="" ? "" : "(again)") : x.Method+x.PathAndQuery.Substring("/api/v1".Length)));
				Kit.Server.ClearRequests();
				return asked;
			}

			public void Happens(string type,long patNum) {
				ApiEvent apiEvent=new ApiEvent { EventNum=Practice.Change(),Type=type,PatNum=patNum };
				if(Stream.History.Add(apiEvent,out _)) {
					(Screen.Saved as IApiEventFollower)?.Hear(new ApiEventNews(ApiEventNewsKind.Event,apiEvent,"s1"));
				}
			}

			public void Dispose() {
				Screen.Dispose();
				Stream.Dispose();
				Kit.Dispose();
				_prefsFilled.Dispose();
				PracticeClock.FuncGetPracticeTimeOverride=null;
			}
		}

		private FamilyRig _rig=null!;

		[TestInitialize]
		public void TestInitialize() {
			_rig=new FamilyRig();
		}

		[TestCleanup]
		public void TestCleanup() {
			_rig.Dispose();
		}

		#region One question
		[TestMethod]
		public void APatient_IsOneCall_AndAnOpening_AndTheNextReadsOfThePatientAreNone() {
			_rig.Ask(10);
			_rig.Settle();
			Assert.AreEqual("10",_rig.TakeAsked());
			CollectionAssert.AreEqual(new[] { "10 Sampletown" },_rig.ListDrawn);
			_rig.Ask(10);
			_rig.Settle();
			Assert.AreEqual("",_rig.TakeAsked(),"Nothing changed.");
			_rig.Ask(10,isAnew:true);
			_rig.Settle();
			Assert.AreEqual("10(again)",_rig.TakeAsked());
			_rig.Ask(20);
			_rig.Settle();
			Assert.AreEqual("20",_rig.TakeAsked());
			_rig.Ask(10);
			_rig.Settle();
			Assert.AreEqual("10",_rig.TakeAsked(),"Opened again.");
		}

		[TestMethod]
		public void AfterLeaving_NothingIsAsked_AndComingBackIsAnOpening() {
			_rig.Open(10);
			_rig.Screen.Leave();
			Assert.IsNull(_rig.Screen.Shown);
			_rig.Happens("patient.updated",10);
			_rig.Settle();
			Assert.AreEqual("",_rig.TakeAsked());
			_rig.Ask(10);
			_rig.Settle();
			Assert.AreEqual("10",_rig.TakeAsked());
		}

		[TestMethod]
		public void AnotherPatientChosenMeanwhile_OnlyTheLastIsDrawn_AndOnlyWhatFollowsThatOne() {
			using ManualResetEventSlim holdReads=new ManualResetEventSlim();
			_rig.Practice.HoldReads=holdReads;
			List<string> listFollowed=new List<string>();
			_rig.Ask(10);
			_rig.Screen.WhenShown(() => listFollowed.Add("10"));
			ApiEventsFollowedTests.WaitUntil(() => {
				_rig.RunWindow();
				return _rig.Practice.IsReading;
			},"the first");
			_rig.Ask(20);
			_rig.Screen.WhenShown(() => listFollowed.Add("20"));
			Assert.IsNull(_rig.Screen.Shown);
			_rig.Practice.HoldReads=null;
			holdReads.Set();
			_rig.Settle();
			CollectionAssert.AreEqual(new[] { "20 Sampletown" },_rig.ListDrawn);
			CollectionAssert.AreEqual(new[] { "20" },listFollowed);
			_rig.Screen.WhenShown(() => listFollowed.Add("20 again"));
			Assert.AreEqual(1,listFollowed.Count,"Never before the caller has gone on.");
			_rig.RunWindow();
			Assert.AreEqual(2,listFollowed.Count);
		}

		[TestMethod]
		public void AnEvent_OfAnyoneInTheFamily_ReadsItAgain_AStrangersNot() {
			_rig.Open(10);
			_rig.Happens("patient.updated",11);
			_rig.Settle();
			Assert.AreEqual("10(again)",_rig.TakeAsked());
			_rig.Happens("patient.updated",500);
			_rig.Happens("claim.updated",10);
			_rig.Settle();
			Assert.AreEqual("",_rig.TakeAsked());
		}

		///<summary>The budget of section 1.1: with a save, no question for the screen.</summary>
		[TestMethod]
		public void ASaveMadeInTheModule_BringsItWithItsAnswer() {
			B.Patient patient=PatientsKit.MakePatient(10);
			_rig.Kit.AddDocument(ApiRowTables.Get<B.Patient>(),ApiOperations.UpdatePatient,patient,"SameForFamily");
			_rig.Practice.FuncGetFacts=patNum => {
				FamilyFacts familyFacts=FamilyPractice.MakeFamily(patNum);
				familyFacts.Members[0].City=(string)_rig.Kit.Lists.Documents["/patients/10"]["City"]!;
				return familyFacts;
			};
			_rig.Open(10);
			B.Patient patientNew=patient.Copy();
			patientNew.City="Elsewhere";
			using(ApiSaveScope.For(_rig.Screen.Saved)) {
				B.Patients.Update(patientNew,patient);
			}
			_rig.Settle();
			Assert.AreEqual("GET/patients/10 PUT/patients/10",_rig.TakeAsked());
			CollectionAssert.AreEqual(new[] { "10 Elsewhere" },_rig.ListDrawn);
		}

		[TestMethod]
		public void WithoutAnAnswer_ItSaysSo_AndComesByItself() {
			_rig.Practice.IsDown=true;
			_rig.Ask(10);
			_rig.Settle(3);
			Assert.AreEqual(ScreenLoadState.Failed,_rig.Screen.State);
			Assert.AreEqual(503,((ApiException)_rig.ExceptionFailed!).Status);
			_rig.Practice.IsDown=false;
			_rig.Settle(60);
			Assert.AreEqual(ScreenLoadState.Shown,_rig.Screen.State);
			//What is shown stays when a later read has no answer
			_rig.Practice.IsDown=true;
			_rig.Ask(10,isAnew:true);
			_rig.Settle();
			Assert.AreEqual(ScreenLoadState.Shown,_rig.Screen.State);
			Assert.IsNotNull(_rig.Screen.Shown);
		}

		[TestMethod]
		public void SomebodyElseSignedIn_WhatWasShownIsNotForThem_AndTheirReadIsAnOpening() {
			_rig.Open(10);
			_rig.SignIn=2;
			Assert.IsTrue(_rig.Screen.IsOfAnotherSignIn);
			_rig.Ask(10);
			Assert.IsNull(_rig.Screen.Shown);
			_rig.Settle();
			Assert.AreEqual("10",_rig.TakeAsked());
		}

		[TestMethod]
		public void ADrawingThatFails_IsSaid_AndNotLeftAsLoading() {
			_rig.ExceptionInDrawing=new InvalidOperationException("Half drawn.");
			_rig.Ask(10);
			try {
				_rig.Settle();
			}
			catch(InvalidOperationException) {//on to the window's own handler
			}
			Assert.AreEqual(ScreenLoadState.Failed,_rig.Screen.State);
			Assert.AreSame(_rig.ExceptionInDrawing,_rig.ExceptionFailed);
			Assert.IsNull(_rig.Screen.Shown);
		}
		#endregion One question

		#region What is made of the answer
		private static FamilyModuleData Read(FamilyFacts familyFacts,FamilyModuleParts parts=PARTS) {
			FamilyModuleQuestion familyModuleQuestion=new FamilyModuleQuestion(familyFacts.PatNum,parts);
			return new FamilyModuleData(familyModuleQuestion,familyFacts.ToAnswer(ScreenPractice.ReadQuery("Parts="+familyModuleQuestion.MakeCall().Query![0].Value)["Parts"]));
		}

		[TestMethod]
		public void AMaskedBirthDate_IsLeftOut_AndTheAgeIsToldAllTheSame() {
			FamilyFacts familyFacts=FamilyPractice.MakeFamily(10);
			familyFacts.Members[0].Birthdate=familyFacts.Today.AddYears(-41).AddMonths(-3);
			familyFacts.Members[0].SSN="123456789";
			familyFacts.Members[1].Birthdate=DateTime.MinValue;
			B.FamilyModules.LoadData loadData=Read(familyFacts).LoadData;
			Assert.IsFalse(loadData.IsBirthdateLeftOut(loadData.Pat));
			familyFacts.IsBirthdateMasked=true;
			familyFacts.IsSsnMasked=true;
			loadData=Read(familyFacts).LoadData;
			Assert.IsTrue(loadData.IsBirthdateLeftOut(loadData.Pat));
			Assert.AreEqual(41,loadData.Pat.Age);
			Assert.AreEqual("41",loadData.GetAgeText(loadData.Pat));
			Assert.IsFalse(loadData.Pat.IsBirthdateTold);
			Assert.ThrowsExactly<B.ColumnNotKnownException>(() => loadData.Pat.Birthdate,"it is never read as no birth date");
			Assert.IsTrue((bool)typeof(B.TableBase).GetMethod("IsColumnNotKnown",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(loadData.Pat,new object[] { "Birthdate" })!,
				"Saving the row does not empty the stored date.");
			Assert.AreEqual("xxxxx6789",loadData.Pat.SsnShown);
			//Nobody without a birth date has one that is hidden
			Assert.IsFalse(loadData.IsBirthdateLeftOut(loadData.Fam.ListPats[1]));
			Assert.AreEqual("",loadData.GetAgeText(loadData.Fam.ListPats[1]));
			Assert.AreEqual(0,loadData.Fam.ListPats[1].Age);
		}

		[TestMethod]
		public void AMaskedNumber_IsDrawnWithItsDashes() {
			CultureKeeper(() => {
				Assert.AreEqual("xxx-xx-6789",B.Patients.SSNFormatHelper("xxxxx6789",false));
				Assert.AreEqual("xxx-xx-6789",B.Patients.SSNFormatHelper("123456789",true));
				Assert.AreEqual("X1234567L",B.Patients.SSNFormatHelper("X1234567L",false),"A foreign number is as it was typed.");
				Assert.AreEqual("xx/xx/xxxx",B.Patients.GetBirthdateMask());
			});
		}

		private static void CultureKeeper(Action action) {
			System.Globalization.CultureInfo cultureInfo=Thread.CurrentThread.CurrentCulture;
			Thread.CurrentThread.CurrentCulture=new System.Globalization.CultureInfo("en-US");
			try {
				action();
			}
			finally {
				Thread.CurrentThread.CurrentCulture=cultureInfo;
			}
		}

		[TestMethod]
		public void APartThatWasAskedForAndIsMissing_IsNoEmptyList() {
			foreach(string part in new[] { "PatientNote","Insurance","Recalls","SuperFamilyMembers","Clones","PopUps","MemberFacts" }) {
				FamilyFacts familyFacts=FamilyPractice.MakeFamily(10);
				familyFacts.PartMissing=part;
				Assert.ThrowsExactly<ApiException>(() => Read(familyFacts),part);
			}
			FamilyFacts familyFactsFewer=FamilyPractice.MakeFamily(10);
			B.FamilyModules.LoadData loadData=Read(familyFactsFewer,FamilyModuleParts.PatientNote).LoadData;
			Assert.AreEqual(0,loadData.ListPatPlans.Count+loadData.ListRecalls.Count+loadData.SuperFamilyMembers.Count,"What was not asked for is empty.");
		}

		[TestMethod]
		public void WhoIsNamedOutsideTheFamily_ComesWithTheAnswer_AndSomebodyWhoIsGoneHasNoName() {
			FamilyFacts familyFacts=FamilyPractice.MakeFamily(10);
			familyFacts.OtherPatients.Add(new B.Patient { PatNum=77,LName="Fictional",FName="Finn",MiddleI="Q",Preferred="Fin" });
			B.FamilyModules.LoadData loadData=Read(familyFacts).LoadData;
			Assert.AreEqual("Fictional, 'Fin' Finn Q",loadData.GetPatientNamed(77).GetNameLF());
			Assert.AreEqual("Ann",loadData.GetPatientNamed(10).FName);
			Assert.AreEqual(0,loadData.GetPatientNamed(99).PatNum);
		}

		[TestMethod]
		public void ACoverageWhosePlanIsGone_IsNamedForItsRepair_UnlessItsSubscriptionIsGoneToo() {
			FamilyFacts familyFacts=FamilyPractice.MakeFamily(10);
			familyFacts.InvalidPatPlans.Add(new PatPlanInvalid { PatPlanNum=1,PatNum=10,InsSubNum=31 });
			familyFacts.InvalidPatPlans.Add(new PatPlanInvalid { PatPlanNum=2,PatNum=10,InsSubNum=32,IsSubscriptionGone=true });
			familyFacts.InvalidPatPlans.Add(new PatPlanInvalid { PatPlanNum=3,PatNum=11,InsSubNum=33 });
			CollectionAssert.AreEqual(new long[] { 31 },Read(familyFacts).ListInsSubNumsToRepair.ToArray());
		}
		#endregion What is made of the answer
	}
}
