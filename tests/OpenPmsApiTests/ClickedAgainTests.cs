// Clicks that make what they save anew each time (docs/port-notes/API-ROWS.md): Save TP, the account's sales tax procedure, a group note, a new appointment, and a text on the tooth chart, a problem and an intervention.
// The answer is lost and the same click comes again: it is there once, and staff are asked where only they can know. Two clicks that were answered are two. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ClickedAgainTests {
		private readonly List<ApiQuestion> _listQuestions=new List<ApiQuestion>();

		private Func<ApiQuestion,string?> Answer(string? value) {
			return x => {
				_listQuestions.Add(x);
				return value;
			};
		}

		private static string? Never(ApiQuestion apiQuestion) {
			throw new AssertFailedException("Asked: "+apiQuestion.Text);
		}

		///<summary>It is carried out, and its answer never comes, nor that of the transport's own second try.</summary>
		private static void Lose(FakeSetupListsApi fakeSetupListsApi,Action action) {
			fakeSetupListsApi.CountAnswersToLose=10;
			try {
				Assert.ThrowsExactly<ApiUnavailableException>(action);
			}
			finally {
				fakeSetupListsApi.CountAnswersToLose=0;
			}
		}

		#region Save TP
		private const string CHANGED="It is kept as it was at the first try: what was changed since then is not in it.";
		private double _fee;

		private long SaveTp(string heading,Func<ApiQuestion,string?> funcAsk,params long[] arrayProcNums) {
			return B.TreatPlans.CreateArchivedTreatPlan(new B.TreatPlan { PatNum=5,Heading=heading,DateTP=new DateTime(2026,12,23) },new B.Patient { PatNum=5 },
				arrayProcNums.Select(x => new B.ProcTP { ProcNumOrig=x,Descript="Filling",FeeAmt=_fee }).ToList(),new List<B.TreatPlanAttach>(),TreatPlansApiKit.PLAN,funcAsk);
		}

		private static TreatPlansApiKit MakePlansKit() {
			TreatPlansApiKit treatPlansApiKit=new TreatPlansApiKit();
			treatPlansApiKit.ServeNewPlan(ApiOperations.SaveTreatPlan,B.TreatPlanStatus.Saved,(call,jsonObject) => jsonObject["Heading"]=call.Body["Heading"]!.DeepClone());
			treatPlansApiKit.ServeInStep(ApiOperations.SynchronizeTreatPlans,isChanged:false);
			return treatPlansApiKit;
		}

		///<summary>The module reads the plans again after the first try, which puts them in step, so that a save is in between. The heading that is proposed can then be another one.</summary>
		[TestMethod]
		[DataRow("Option A")]
		[DataRow("Option A (1)")]
		public void SaveTp_AfterALostAnswer_IsAskedAbout_AndIsThereOnce(string headingSecond) {
			using TreatPlansApiKit kit=MakePlansKit();
			Lose(kit.Api,() => SaveTp("Option A",Never,41,42));
			OpenPmsDentalBusiness.Api.TreatPlansArea.TreatPlanSaves.Synchronize(5);
			Assert.ThrowsExactly<ApiConfirmDeclinedException>(() => SaveTp(headingSecond,Answer(null),41,42));
			Assert.AreEqual(1,kit.Api.Documents.Count,"Cancel saves nothing.");
			long treatPlanNum=SaveTp(headingSecond,Answer(EnteredAgain.ChoiceSame),42,41);
			Assert.AreEqual(TreatPlansApiKit.PathOf(treatPlanNum),kit.Api.Documents.Single().Key);
			Assert.AreEqual("Option A",(string?)kit.Api.Documents.Single().Value["Heading"]);
			Assert.AreEqual(2,_listQuestions.Count);
			StringAssert.StartsWith(_listQuestions[0].Text,"Saving the treatment plan \"Option A\" got no answer at ");
			StringAssert.Contains(_listQuestions[0].Text,"look at the list of treatment plans.");
			SaveTp(headingSecond,Never,41,42);//answered: the next one is another one
			Assert.AreEqual(2,kit.Api.Documents.Count);
		}

		///<summary>The first one is saved word for word, whether it was there or not: the question says so when what staff see now is another one, such as another fee.</summary>
		[TestMethod]
		[DataRow("Option A",100,false)]
		[DataRow("Option A (1)",100,true)]
		[DataRow("Option A",120,true)]
		public void SaveTp_TheSameOne_ChangedSince_IsSaid(string heading,int fee,bool isSaid) {
			using TreatPlansApiKit kit=MakePlansKit();
			_fee=100;
			Lose(kit.Api,() => SaveTp("Option A",Never,41));
			_fee=fee;
			SaveTp(heading,Answer(EnteredAgain.ChoiceSame),41);
			Assert.AreEqual(1,kit.Api.Documents.Count);
			Assert.AreEqual(100,(double)kit.GetBody()["Rows"]![0]!["FeeAmt"]!);
			Assert.AreEqual(isSaid,_listQuestions.Single().Text.Contains(CHANGED,StringComparison.Ordinal));
		}

		[TestMethod]
		public void SaveTp_AnotherOne_OrOfOtherProcedures_IsSavedToo() {
			using TreatPlansApiKit kit=MakePlansKit();
			Lose(kit.Api,() => SaveTp("Option A",Never,41,42));
			SaveTp("Option A",Never,41);
			Assert.AreEqual(2,kit.Api.Documents.Count);
			SaveTp("Option A",Answer(EnteredAgain.ChoiceOther),41,42);
			Assert.AreEqual(3,kit.Api.Documents.Count);
		}

		///<summary>Staff deleted the first one, whose answer they never saw.</summary>
		[TestMethod]
		public void SaveTp_TheFirstOneWasDeletedSince_IsSaid_AndTheNextClickSavesIt() {
			using TreatPlansApiKit kit=MakePlansKit();
			Lose(kit.Api,() => SaveTp("Option A",Never,41));
			kit.Api.Delete(kit.Api.Documents.Single().Key);
			Assert.AreEqual(MoneySaves.CodeDeletedSince,Assert.Throws<ApiException>(() => SaveTp("Option A",Answer(EnteredAgain.ChoiceSame),41)).Code);
			Assert.AreEqual(0,kit.Api.Documents.Count);
			SaveTp("Option A",Never,41);
			Assert.AreEqual(1,kit.Api.Documents.Count);
		}
		#endregion Save TP

		#region The account's sales tax, a group note
		private static ProceduresApiKit MakeProceduresKit() {
			ProceduresApiKit proceduresApiKit=new ProceduresApiKit();
			proceduresApiKit.ServeCreate();
			B.ProcedureCodes.FillCacheFromTable(B.Crud.ProcedureCodeCrud.ListToTable(new List<B.ProcedureCode> { new B.ProcedureCode { CodeNum=31,ProcCode="Z0001" } },"ProcedureCode"));
			return proceduresApiKit;
		}

		///<summary>The window of the first one was closed without saving, and the menu clicked again: the patient was charged the tax twice.</summary>
		[TestMethod]
		public void SalesTax_AfterALostAnswer_IsAskedAbout_AndIsChargedOnce() {
			using ProceduresApiKit kit=MakeProceduresKit();
			try {
				void Charge(Func<ApiQuestion,string?> funcAsk) {
					B.Procedure procedure=ProceduresApiKit.MakeProcedure(ProcedureSaves.PROCNUM_UNSAVED,x => {
						x.ProcStatus=B.ProcStat.C;
						x.ProcFee=12.34;
					});
					ProcedureSaves.Create(new ProcedureSave(procedure,procedure.Copy()) { IsQuickAdd=true,Source=ProcedureSources.SalesTax,SalesTaxProcNums=new List<long> { 41,42 } },funcAsk);
				}
				Lose(kit.Api,() => Charge(Never));
				Charge(Answer(EnteredAgain.ChoiceSame));
				Assert.AreEqual(1,kit.Api.Documents.Count);
				StringAssert.StartsWith(_listQuestions.Single().Text,"The entry of Z0001");
				Charge(Never);
				Assert.AreEqual(2,kit.Api.Documents.Count);
			}
			finally {
				B.ProcedureCodes.ClearCache();
			}
		}

		[TestMethod]
		public void AGroupNote_AfterALostAnswer_IsAskedAbout_AndIsThereOnce() {
			using ProceduresApiKit kit=new ProceduresApiKit();
			int count=0;
			kit.Api.Serve(ApiOperations.CreateProcedureGroupNote,call => {
				count++;
				kit.Api.Documents[ProceduresApiKit.PathOf(50+count)]=new JsonObject { ["ProcNum"]=50+count,["ProcStatus"]="EC" };
				return new JsonObject { ["ProcNum"]=50+count,["PatNum"]=5,["ProvNum"]=2,["ProcDate"]="2026-12-20",["Note"]=call.Body["Note"]!.DeepClone(),["UserNum"]=7,["IsSigned"]=false,
					["ProcNums"]=call.Body["ProcNums"]!.DeepClone() };
			});
			long Create(Func<ApiQuestion,string?> funcAsk,decimal stroke=0) {
				B.Procedure procedureGroup=ProceduresApiKit.MakeProcedure(ProcedureSaves.PROCNUM_UNSAVED,x => { x.Note="For both."; x.ProcDate=new DateTime(2026,12,20); });
				GroupNotesApi.Create(procedureGroup,new List<long> { 41,42 },new List<long>(),false,
					stroke==0 ? null : new ProcNoteSignature { Strokes=new List<List<List<decimal>>> { new List<List<decimal>> { new List<decimal> { stroke,stroke },new List<decimal> { 9,9 } } } },funcAskAgain:funcAsk);
				return procedureGroup.ProcNum;
			}
			Lose(kit.Api,() => Create(Never));
			Assert.AreEqual(51L,Create(Answer(EnteredAgain.ChoiceSame)));
			Assert.AreEqual(1,count);
			StringAssert.StartsWith(_listQuestions.Single().Text,"The group note for these procedures got no answer at ");
			Assert.IsFalse(_listQuestions[0].Text.Contains(CHANGED,StringComparison.Ordinal));
			Create(Never);
			Assert.AreEqual(2,count);
			//Signed, and signed again in another window: another content, and the same group note.
			_listQuestions.Clear();
			Lose(kit.Api,() => Create(Never,1));
			Assert.AreEqual(53L,Create(Answer(EnteredAgain.ChoiceSame),3));
			Assert.AreEqual(3,count);
			StringAssert.Contains(_listQuestions.Single().Text,CHANGED);
		}

		///<summary>Staff say that it is the same one, the answer is lost once more, and they sign again and press again in the same window. The first one is there: that is said at every press, and no second one is made.
		///</summary>
		[TestMethod]
		public void AGroupNote_TheSameOne_LostOnceMore_AndChanged_IsThereOnce() {
			using ProceduresApiKit kit=new ProceduresApiKit();
			int count=0;
			kit.Api.Serve(ApiOperations.CreateProcedureGroupNote,call => {
				count++;
				return new JsonObject { ["ProcNum"]=51,["PatNum"]=5,["ProvNum"]=2,["ProcDate"]="2026-12-20",["Note"]="For both.",["UserNum"]=7,["IsSigned"]=true,["ProcNums"]=new JsonArray(41) };
			});
			void Create(B.Procedure procedureGroup,decimal stroke,Func<ApiQuestion,string?> funcAsk) {
				GroupNotesApi.Create(procedureGroup,new List<long> { 41 },new List<long>(),false,
					new ProcNoteSignature { Strokes=new List<List<List<decimal>>> { new List<List<decimal>> { new List<decimal> { stroke,stroke },new List<decimal> { 9,9 } } } },funcAskAgain:funcAsk);
			}
			B.Procedure Make() => ProceduresApiKit.MakeProcedure(ProcedureSaves.PROCNUM_UNSAVED,x => { x.Note="For both."; x.ProcDate=new DateTime(2026,12,20); });
			Lose(kit.Api,() => Create(Make(),1,Never));
			B.Procedure procedureGroupSecond=Make();
			Lose(kit.Api,() => Create(procedureGroupSecond,2,Answer(EnteredAgain.ChoiceSame)));
			for(int i=0;i<3;i++) {
				Assert.AreEqual("idempotency_mismatch",Assert.Throws<ApiException>(() => Create(procedureGroupSecond,3,Never)).Code);
			}
			Assert.AreEqual(1,count);
		}
		#endregion The account's sales tax, a group note

		///<summary>A double click on the schedule stores the appointment as its window opens. Its answer was lost, and the window did not open: the second double click opens that one.</summary>
		[TestMethod]
		public void ANewAppointment_AfterALostAnswer_IsThatOne() {
			using AppointmentsApiKit kit=new AppointmentsApiKit();
			kit.ServePlaced(ApiOperations.SaveAppointmentEdit);
			B.Appointment DoubleClick(DateTime dateTime) {
				B.Appointment appointment=AppointmentsApiKit.MakeAppointment(0,x => x.AptDateTime=dateTime);
				AppointmentEdits.StoreDraft(appointment,null);
				return appointment;
			}
			DateTime dateTimeFirst=new DateTime(2026,12,28,9,0,0);
			Lose(kit.Api,() => DoubleClick(dateTimeFirst));
			Assert.AreEqual(AppointmentsApiKit.PathOf(DoubleClick(dateTimeFirst).AptNum),kit.Api.Documents.Single().Key);
			DoubleClick(dateTimeFirst.AddHours(1));
			Assert.AreEqual(2,kit.Api.Documents.Count);
		}

		///<summary>Rows that a click makes: the same content as the next save after no answer came is the same row; answered, or after another save, it is another one.</summary>
		[TestMethod]
		[DataRow("text")]
		[DataRow("problem")]
		[DataRow("intervention")]
		public void ARowOfAClick_AfterALostAnswer_IsThereOnce(string kind) {
			using ClinicalKit kit=new ClinicalKit();
			void Click(string text) {
				switch(kind) {
					case "text":
						B.ToothInitial toothInitial=new B.ToothInitial { PatNum=5,InitialType=B.ToothInitialType.Text,ColorDraw=Color.Black };
						toothInitial.SetText(new PointF(),text);
						B.ToothInitials.Insert(toothInitial);
						return;
					case "problem":
						B.Diseases.Insert(new B.Disease { PatNum=5,DiseaseDefNum=text=="watch" ? 7 : 8 });
						return;
					default:
						B.Interventions.Insert(new B.Intervention { PatNum=5,ProvNum=2,DateEntry=new DateTime(2026,12,28),CodeValue=text,CodeSystem="CPT",CodeSet=B.InterventionCodeSet.TobaccoCessation });
						return;
				}
			}
			ApiRowTable apiRowTable=kind=="text" ? ApiRowTables.Get<B.ToothInitial>() : kind=="problem" ? ApiRowTables.Get<B.Disease>() : ApiRowTables.Get<B.Intervention>();
			void LoseRow(string text) {
				kit.Rows.CountAnswersToLose=2;
				Assert.ThrowsExactly<ApiUnavailableException>(() => Click(text));
				kit.Rows.CountAnswersToLose=0;
			}
			LoseRow("watch");
			Click("watch");
			Assert.AreEqual(1,kit.Rows.GetAll(apiRowTable).Count);
			Click("watch");
			Assert.AreEqual(2,kit.Rows.GetAll(apiRowTable).Count,"answered: another one");
			LoseRow("watch");
			Click("fracture");
			Assert.AreEqual(4,kit.Rows.GetAll(apiRowTable).Count,"another content");
		}
	}
}
