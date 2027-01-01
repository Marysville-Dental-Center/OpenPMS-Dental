// MA-ROUTE-TP (docs/specs/api-treatment-plans.md): the saves of treatment plans through the OpenPMS API against the fake one: the audit, a current plan, priorities,
// the note, a plan saved as a copy, a saved plan and its rows, the default note and the maintenance checks: the request, what the program's plan holds afterwards,
// a refusal, someone else's change and an answer lost. No database exists in this suite. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using BPROCTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.TreatPlansArea;
using B=OpenPmsDentalBusiness;
using static OpenPmsApi.Tests.TreatPlansApiKit;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class TreatPlansSaveTests {
		private TreatPlansApiKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new TreatPlansApiKit();
		}

		[TestCleanup]
		public void TestCleanup() {
			_kit.Dispose();
		}

		private static void AssertJson(string expected,JsonNode? jsonNode) {
			ProceduresApiKit.AssertJson(expected,jsonNode);
		}

		private static FakeSetupListsApi.Refusal Refused(int status,string code,string words) {
			return ProceduresApiKit.Refused(status,code,words);
		}

		private static List<B.Procedure> Procs(params long[] arrayProcNums) {
			return arrayProcNums.Select(x => new B.Procedure { ProcNum=x }).ToList();
		}

		#region The area
		[TestMethod]
		public void TheArea_IsOff_WithItsFeatureAndOperations() {
			CollectionAssert.DoesNotContain(ApiRouting.AreasInThisBuild.ToList(),ApiArea.TreatmentPlans,"Switched on with procedures and appointments, in a later release.");
			Assert.AreEqual(("/treatplans","TreatmentPlansArea"),ApiRouting.GetFeature(ApiArea.TreatmentPlans));
			Assert.AreEqual("treatment plans",ApiRouting.GetAreaText(ApiArea.TreatmentPlans));
			CollectionAssert.AreEquivalent(new[] { "getTreatPlan","listTreatPlans","synchronizeTreatPlans","createTreatPlan","saveTreatPlanEdit","updateTreatPlan","deleteTreatPlan",
				"setTreatPlanPriorities","replaceTreatPlanNotes","saveTreatPlan","signTreatPlan","runTreatPlansMaintenanceCheck","getProcTP","updateProcTP","deleteProcTP" },
				ApiRouting.GetOperationIds(ApiArea.TreatmentPlans).ToList());
		}

		[TestMethod]
		public void WithTheAreaOff_TheProgramWritesItself_AndNeverAsksTheApi() {
			ApiRouting.FuncIsRoutedOverride=null;//as in the program: the area is not in AreasInThisBuild
			Assert.IsFalse(TreatPlanCalls.IsOn());
			Assert.IsFalse(TreatPlanCalls.IsRouted());
			B.TreatPlan treatPlan=MakePlan(B.TreatPlanStatus.Inactive);
			B.TreatPlan treatPlanNew=MakePlan(B.TreatPlanStatus.Inactive,x => x.Heading="Another");
			Action[] arrayWriters=new Action[] {//each waits some seconds for a database that is not there
				() => B.TreatPlans.AuditPlans(5,B.TreatPlanType.Insurance),
				() => B.TreatPlans.Update(treatPlanNew,treatPlan),
				() => B.TreatPlans.UpdateNote(PLAN,"x"),
				() => B.TreatPlans.SetPriorityForProcs(treatPlan,3,new List<long> { 41 },1),
				() => B.TreatPlans.CreateArchivedTreatPlan(treatPlan,new B.Patient { PatNum=5 },new List<B.ProcTP>(),new List<B.TreatPlanAttach>(),PLAN),
				() => B.TreatPlanAttaches.UpdatePriorities(new List<B.TreatPlanAttach> { new B.TreatPlanAttach { TreatPlanNum=PLAN,ProcNum=41 } },5),
				() => B.ProcTPs.Delete(new B.ProcTP { ProcTPNum=71 }),
				() => B.DatabaseMaintenances.TreatPlansInvalid(false,B.DbmMode.Fix),
			};
			for(int i=0;i<arrayWriters.Length;i++) {
				Exception? exception=null;
				try {
					arrayWriters[i]();
				}
				catch(Exception ex) {
					exception=ex;
				}
				Assert.IsNotNull(exception,i+": the direct code writes to a database, and this suite has none.");
				Assert.IsNotInstanceOfType<ApiException>(exception);
				Assert.IsNotInstanceOfType<InvalidOperationException>(exception,i+": the guard is for the area on.");
			}
			_kit.AssertRequests();
		}

		[TestMethod]
		public void Writers_ThatWouldWriteBesideTheApi_Stop() {
			B.TreatPlan treatPlan=MakePlan(B.TreatPlanStatus.Active);
			Dictionary<string,Action> dictWriters=new Dictionary<string,Action> {
				["TreatPlans.Insert"]=() => B.TreatPlans.Insert(treatPlan),
				["TreatPlans.Update"]=() => B.TreatPlans.Update(treatPlan,treatPlan.Copy()),
				["TreatPlans.SyncTreatPlanStatusWithProcs"]=() => B.TreatPlans.SyncTreatPlanStatusWithProcs(treatPlan,true,new List<B.TreatPlanAttach>(),
					new List<B.TreatPlanAttach>(),new List<B.Procedure>()),
				["TreatPlans.SetOtherActiveTPsToInactive"]=() => B.TreatPlans.SetOtherActiveTPsToInactive(treatPlan),
				["TreatPlans.UpdateNotes"]=() => B.TreatPlans.UpdateNotes("x",new List<long> { PLAN }),
				["TreatPlans.RemoveMobileAppDeviceNum"]=() => B.TreatPlans.RemoveMobileAppDeviceNum(1),
				["TreatPlanAttaches.SetPriorityForTreatPlanProcs"]=() => B.TreatPlanAttaches.SetPriorityForTreatPlanProcs(1,PLAN,new List<long> { 41 }),
				["TreatPlanAttaches.Insert"]=() => B.TreatPlanAttaches.Insert(new B.TreatPlanAttach()),
				["TreatPlanAttaches.Update"]=() => B.TreatPlanAttaches.Update(new B.TreatPlanAttach()),
				["TreatPlanAttaches.Delete"]=() => B.TreatPlanAttaches.Delete(1),
				["TreatPlanAttaches.DeleteMany"]=() => B.TreatPlanAttaches.DeleteMany(new List<B.TreatPlanAttach> { new B.TreatPlanAttach() }),
				["TreatPlanAttaches.Sync"]=() => B.TreatPlanAttaches.Sync(new List<B.TreatPlanAttach>(),PLAN),
				["TreatPlanAttaches.DeleteOrphaned"]=() => B.TreatPlanAttaches.DeleteOrphaned(),
				["ProcTPs.SetPriorityForTreatPlanProcs"]=() => B.ProcTPs.SetPriorityForTreatPlanProcs(1,PLAN,new List<long> { 41 }),
				["ProcTPs.Insert"]=() => B.ProcTPs.Insert(new B.ProcTP()),
				["ProcTPs.Update"]=() => B.ProcTPs.Update(new B.ProcTP()),
				["ProcTPs.DeleteForTP"]=() => B.ProcTPs.DeleteForTP(PLAN),
				["TreatPlanParams.Insert"]=() => B.TreatPlanParams.Insert(new B.TreatPlanParam()),
				["TreatPlanParams.Update"]=() => B.TreatPlanParams.Update(new B.TreatPlanParam()),
				["TreatPlanParams.Delete"]=() => B.TreatPlanParams.Delete(1),
				["TreatPlanParams.DeleteByTreatPlanNum"]=() => B.TreatPlanParams.DeleteByTreatPlanNum(PLAN),
				["TreatPlanParams.RemoveAllByPatNum"]=() => B.TreatPlanParams.RemoveAllByPatNum(5),
			};
			foreach(KeyValuePair<string,Action> keyValuePair in dictWriters) {
				StringAssert.StartsWith(Assert.ThrowsExactly<InvalidOperationException>(keyValuePair.Value,keyValuePair.Key).Message,keyValuePair.Key+" writes the database");
			}
			_kit.AssertRequests();
		}
		#endregion The area

		#region The audit
		[TestMethod]
		public void Audit_IsOneRequest_AndReadsTheGroupsAgainOnlyWhenSomethingChanged() {
			_kit.ServeInStep(ApiOperations.SynchronizeTreatPlans,isChanged:false);
			Assert.AreEqual("",B.TreatPlans.AuditPlans(5,B.TreatPlanType.Insurance));
			AssertJson("{'PatNum':5}",_kit.GetBody());
			_kit.AssertRequests("POST /treatplans/Synchronize");
			Assert.AreEqual(0,_kit.CountMultiVisitsRefreshed);
			_kit.ServeInStep(ApiOperations.SynchronizeTreatPlans,isChanged:true);
			B.TreatPlans.AuditPlans(5,B.TreatPlanType.Insurance);
			Assert.AreEqual(1,_kit.CountMultiVisitsRefreshed);
		}

		///<summary>It runs at every reading of a module: the module must still show the plans, and say that they may be old.</summary>
		[TestMethod]
		public void Audit_Refused_NeverThrows_AndSaysSo() {
			_kit.ServeInStep(ApiOperations.SynchronizeTreatPlans,isChanged:true);
			_kit.Api.RefusalNext=Refused(403,"forbidden","Synthetic words.");
			StringAssert.StartsWith(B.TreatPlans.AuditPlans(5,B.TreatPlanType.Insurance),"not up to date");
			Assert.AreEqual(0,_kit.CountMultiVisitsRefreshed);
		}

		[TestMethod]
		public void PlanType_EveryCurrentPlanOfTheOtherType_NoSavedOne() {
			(B.TreatPlan treatPlan,B.TreatPlan _)=_kit.Open(B.TreatPlanStatus.Active);
			JsonArray jsonArray=new JsonArray(ApiRowValues.ToJson(ApiRowTables.Get<B.TreatPlan>(),treatPlan),
				ApiRowValues.ToJson(ApiRowTables.Get<B.TreatPlan>(),MakePlan(B.TreatPlanStatus.Inactive,x => { x.TreatPlanNum=62; x.TPType=B.TreatPlanType.Discount; })),
				ApiRowValues.ToJson(ApiRowTables.Get<B.TreatPlan>(),MakePlan(B.TreatPlanStatus.Saved,x => x.TreatPlanNum=63)));
			_kit.Api.Documents["/treatplans"]=new JsonObject { ["Items"]=jsonArray,["Next"]=null,["ServerDateTime"]="2026-12-23T09:00:00-08:00" };
			_kit.ServePlan(ApiOperations.UpdateTreatPlan);
			TreatPlanSaves.SetTypes(5,B.TreatPlanType.Discount);
			AssertJson("{'TPType':'Discount'}",_kit.GetBody());
			_kit.AssertRequests("GET /treatplans?PatNum=5&Limit=100&Offset=0","GET /treatplans/61","PUT /treatplans/61");
			Assert.AreEqual(B.TreatPlanType.Discount,_kit.GetStored().TPType);
		}
		#endregion The audit

		#region An active or inactive plan
		[TestMethod]
		public void NewPlan_IsCreatedWithItsProcedures_AndGetsItsNumber() {
			_kit.ServeNewPlan(ApiOperations.CreateTreatPlan,B.TreatPlanStatus.Inactive,(call,jsonObject) => jsonObject["Heading"]=call.Body["Heading"]!.DeepClone());
			B.TreatPlan treatPlan=new B.TreatPlan { PatNum=5,Heading="Option B",Note="A note.",TPStatus=B.TreatPlanStatus.Inactive,TPType=B.TreatPlanType.Discount };
			TreatPlanSaves.SaveCurrent(treatPlan,null,false,Procs(41,42));
			AssertJson("{'Heading':'Option B','Note':'A note.','TPType':'Discount','ProcNums':[41,42],'PatNum':5}",_kit.GetBody());
			_kit.AssertRequests("POST /treatplans");
			Assert.AreEqual(901,treatPlan.TreatPlanNum);
			Assert.AreEqual(1,_kit.CountMultiVisitsRefreshed);
		}

		///<summary>Save pressed again after a lost answer makes no second plan.</summary>
		[TestMethod]
		public void NewPlan_AnswerLost_SavedAgain_IsOnePlan() {
			_kit.ServeNewPlan(ApiOperations.CreateTreatPlan,B.TreatPlanStatus.Inactive,(call,jsonObject) => { });
			_kit.Api.CountAnswersToLose=10;//also those of the transport's own retries
			B.TreatPlan treatPlan=new B.TreatPlan { PatNum=5,Heading="Option B",TPStatus=B.TreatPlanStatus.Inactive };
			ApiException ex=Assert.Throws<ApiException>(() => TreatPlanSaves.SaveCurrent(treatPlan,null,false,Procs(41)));
			Assert.AreEqual(0,ex.Status);
			Assert.AreEqual(0,treatPlan.TreatPlanNum);
			_kit.Api.CountAnswersToLose=0;
			TreatPlanSaves.SaveCurrent(treatPlan,null,false,Procs(41));
			Assert.AreEqual(901,treatPlan.TreatPlanNum);
			Assert.AreEqual(1,_kit.Api.Documents.Count);
		}

		[TestMethod]
		public void EditPlan_SendsWhatChanged_AndAllItsProcedures() {
			(B.TreatPlan treatPlan,B.TreatPlan treatPlanOld)=_kit.Open(B.TreatPlanStatus.Active);
			_kit.ServePlan(ApiOperations.SaveTreatPlanEdit);
			treatPlan.Heading="Option A, revised";
			TreatPlanSaves.SaveCurrent(treatPlan,treatPlanOld,false,Procs(41,42,41));
			AssertJson("{'Heading':'Option A, revised','ProcNums':[41,42]}",_kit.GetBody());
			_kit.AssertRequests("GET /treatplans/61","POST /treatplans/61/Edit");
			Assert.AreEqual("Option A, revised",_kit.GetStored().Heading);
		}

		///<summary>A plan the user named back to the program's own name keeps it: the API would rename it, so the heading always goes along.</summary>
		[TestMethod]
		public void MakeActive_SendsTheHeadingAlways() {
			(B.TreatPlan treatPlan,B.TreatPlan treatPlanOld)=_kit.Open(B.TreatPlanStatus.Inactive,x => x.Heading="Inactive Treatment Plan");
			_kit.ServePlan(ApiOperations.SaveTreatPlanEdit,(call,jsonObject) => jsonObject["TPStatus"]="Active");
			treatPlan.TPStatus=B.TreatPlanStatus.Active;//as Make Active sets it
			TreatPlanSaves.SaveCurrent(treatPlan,treatPlanOld,true,Procs());
			AssertJson("{'Heading':'Inactive Treatment Plan','MakeActive':true,'ProcNums':[]}",_kit.GetBody());
			Assert.AreEqual(B.TreatPlanStatus.Active,treatPlan.TPStatus);
		}

		[TestMethod]
		public void EditPlan_ChangedElsewhere_SendsNothing() {
			(B.TreatPlan treatPlan,B.TreatPlan treatPlanOld)=_kit.Open(B.TreatPlanStatus.Inactive);
			_kit.ServePlan(ApiOperations.SaveTreatPlanEdit);
			_kit.Change("TPStatus","Active");
			treatPlan.Note="Mine.";
			Assert.Throws<ApiPreconditionFailedException>(() => TreatPlanSaves.SaveCurrent(treatPlan,treatPlanOld,false,Procs(41)));
			_kit.Change("TPStatus","Inactive");
			_kit.Change("Note","Another's.");
			ApiException ex=Assert.Throws<ApiPreconditionFailedException>(() => TreatPlanSaves.SaveCurrent(treatPlan,treatPlanOld,false,Procs(41)));
			StringAssert.StartsWith(TreatPlanCalls.GetUserText(ex),"This treatment plan was changed on another computer.");
			_kit.AssertRequests("GET /treatplans/61","GET /treatplans/61");
			Assert.AreEqual("Mine.",treatPlan.Note,"The window keeps what was typed.");
		}

		///<summary>A plan that somebody signed while its window was open is a saved one by then: nothing of it is changed, its procedures neither.</summary>
		[TestMethod]
		public void EditPlan_SignedMeanwhile_SendsNothing() {
			(B.TreatPlan treatPlan,B.TreatPlan treatPlanOld)=_kit.Open(B.TreatPlanStatus.Inactive);
			_kit.ServePlan(ApiOperations.SaveTreatPlanEdit);
			_kit.Change("TPStatus","Saved");
			_kit.Change("Signature","c2FtcGxl");
			Assert.Throws<ApiPreconditionFailedException>(() => TreatPlanSaves.SaveCurrent(treatPlan,treatPlanOld,false,Procs(41)));
			_kit.AssertRequests("GET /treatplans/61");
		}

		///<summary>A save without an answer was done after all, and the texts are changed again since: what is stored is this window's own, and is replaced, also with the texts of the opening. Another's is refused.</summary>
		[TestMethod]
		public void EditPlan_AfterASaveWithoutAnAnswer_ItsOwnTextsAreItsOwn() {
			foreach((string stored,string typed,bool isRefused) in new[] { ("First.","First, and more.",false),("First.","",false),("Another's.","First, and more.",true) }) {
				(B.TreatPlan treatPlan,B.TreatPlan treatPlanOld)=_kit.Open(B.TreatPlanStatus.Inactive);
				_kit.ServePlan(ApiOperations.SaveTreatPlanEdit);
				B.TreatPlan treatPlanUnanswered=treatPlan.Copy();
				treatPlanUnanswered.Note="First.";
				treatPlanUnanswered.TPStatus=B.TreatPlanStatus.Active;
				_kit.Change("Note",stored);
				_kit.Change("TPStatus","Active");
				treatPlan.Note=typed=="" ? treatPlanOld.Note : typed;
				string note=treatPlan.Note;
				void Save() => TreatPlanSaves.SaveCurrent(treatPlan,treatPlanOld,true,Procs(41),listTreatPlansUnanswered:new[] { treatPlanUnanswered });
				if(isRefused) {
					Assert.Throws<ApiPreconditionFailedException>(Save);
					continue;
				}
				Save();
				Assert.AreEqual(note,(string?)_kit.GetBody()["Note"]);
			}
		}

		///<summary>The program stores only what was changed in the window, so two people who change different texts both keep theirs.</summary>
		[TestMethod]
		public void EditPlan_AnotherTextChangedElsewhere_BothAreKept() {
			(B.TreatPlan treatPlan,B.TreatPlan treatPlanOld)=_kit.Open(B.TreatPlanStatus.Active);
			_kit.ServePlan(ApiOperations.SaveTreatPlanEdit);
			_kit.Change("Heading","Named at the other desk");
			_kit.Change("TPType","Discount");
			treatPlan.Note="Mine.";
			TreatPlanSaves.SaveCurrent(treatPlan,treatPlanOld,false,Procs(41));
			AssertJson("{'Note':'Mine.','ProcNums':[41]}",_kit.GetBody());
			Assert.AreEqual("Mine.",_kit.GetStored().Note);
			Assert.AreEqual("Named at the other desk",_kit.GetStored().Heading);
			(treatPlan,treatPlanOld)=_kit.Open(B.TreatPlanStatus.Inactive);
			_kit.Change("Heading","Named at the other desk");
			Assert.Throws<ApiPreconditionFailedException>(() => TreatPlanSaves.SaveCurrent(treatPlan,treatPlanOld,true,Procs(41)),"Make Active sends the heading always, which would take away the other one.");
		}

		///<summary>What the program's save and its next audit leave: a procedure completed meanwhile is off the plan, one on an appointment by now is on the active plan.</summary>
		[TestMethod]
		public void EditPlan_TheProceduresAreThoseStillPlanned() {
			List<B.Procedure> listNow=Procs(41,43,44);
			listNow[1].AptNum=9;
			TreatPlanProcedures treatPlanProcedures=new TreatPlanProcedures(new[] { 41L,42L },new[] { 41L,42L },isUnassigned:false);
			Assert.AreEqual("41,43",GetToSave(treatPlanProcedures,Procs(41,42),listNow,new[] { 41L },isActive:true));
			Assert.AreEqual("41",GetToSave(treatPlanProcedures,Procs(41,42),listNow,new[] { 41L },isActive:false));
		}

		private static string GetToSave(TreatPlanProcedures treatPlanProcedures,List<B.Procedure> listProceduresWindow,List<B.Procedure> listProceduresNow,long[] arrayOnPlanNow,bool isActive=false) {
			return string.Join(",",treatPlanProcedures.GetToSave(listProceduresWindow,listProceduresNow,arrayOnPlanNow,isActive).Select(x => x.ProcNum));
		}

		///<summary>41 and 42 were on the plan at the opening. The window has taken 42 off and put 43 on; somebody else has taken 41 off and put 44 on.</summary>
		[TestMethod]
		public void EditPlan_WhatSomebodyElsePutOnOrTookOff_StaysSo() {
			TreatPlanProcedures treatPlanProcedures=new TreatPlanProcedures(new[] { 41L,42L },new[] { 41L,42L },isUnassigned:false);
			List<B.Procedure> listNow=Procs(41,42,43,44,45);
			Assert.AreEqual("43,44",GetToSave(treatPlanProcedures,Procs(41,43),listNow,new[] { 42L,44L }));
			Assert.AreEqual("41,43",GetToSave(treatPlanProcedures,Procs(41,43),listNow,new[] { 41L,42L }),"Nobody else changed anything.");
			Assert.AreEqual("41,43",GetToSave(treatPlanProcedures,Procs(41,43),listNow,new[] { 41L,43L }),"Both did the same.");
			//An active plan showed what is on an appointment, attached or not: taken off here, it is not somebody else's.
			treatPlanProcedures=new TreatPlanProcedures(new[] { 41L },new[] { 41L,42L },isUnassigned:false);
			Assert.AreEqual("41",GetToSave(treatPlanProcedures,Procs(41),listNow,new[] { 41L,42L },isActive:true));
			Assert.AreEqual("41,42",GetToSave(treatPlanProcedures,Procs(41,42),listNow,new[] { 41L },isActive:true),"And left there, it stays, though its appointment is gone.");
		}

		///<summary>The plan of the unassigned procedures loses one by itself when it comes on another plan: made active, it has all that its window showed.</summary>
		[TestMethod]
		public void EditPlan_TheUnassignedOne_KeepsWhatItShowed() {
			TreatPlanProcedures treatPlanProcedures=new TreatPlanProcedures(new[] { 41L,42L },new[] { 41L,42L },isUnassigned:true);
			Assert.AreEqual("41,42,43",GetToSave(treatPlanProcedures,Procs(41,42),Procs(41,42,43),new[] { 42L,43L },isActive:true));
		}

		///<summary>A save without an answer may have been done: what it changed is not somebody else's, also when the user changes it back.</summary>
		[TestMethod]
		public void EditPlan_AfterASaveWithoutAnAnswer_ItsOwnChangesAreItsOwn() {
			TreatPlanProcedures treatPlanProcedures=new TreatPlanProcedures(new[] { 41L,42L },new[] { 41L,42L },isUnassigned:false);
			treatPlanProcedures.NoteUnanswered(Procs(41,43));
			Assert.AreEqual("41,42,44",GetToSave(treatPlanProcedures,Procs(41,42),Procs(41,42,43,44),new[] { 41L,43L,44L }),"42 is back and 43 is off again; 44 is somebody else's.");
		}

		///<summary>The API names the procedure by its number, which says nothing to staff.</summary>
		[TestMethod]
		public void EditPlan_AProcedureCompletedMeanwhile_IsToldWithoutANumber() {
			(B.TreatPlan treatPlan,B.TreatPlan treatPlanOld)=_kit.Open(B.TreatPlanStatus.Active);
			_kit.ServePlan(ApiOperations.SaveTreatPlanEdit);
			_kit.Api.RefusalNext=Refused(422,"not_planned","41 is not a planned procedure of the patient.");
			ApiException ex=Assert.ThrowsExactly<ApiException>(() => TreatPlanSaves.SaveCurrent(treatPlan,treatPlanOld,false,Procs(41)));
			StringAssert.StartsWith(TreatPlanCalls.GetUserText(ex),"A procedure on this plan was completed or deleted");
			_kit.Api.RefusalNext=Refused(422,"on_appointment","Not allowed to move procedures to Available Procedures that are attached to an Appointment.");
			ex=Assert.ThrowsExactly<ApiException>(() => TreatPlanSaves.SaveCurrent(treatPlan,treatPlanOld,false,Procs()));
			Assert.AreEqual("Not allowed to move procedures to Available Procedures that are attached to an Appointment.",TreatPlanCalls.GetTextShown(ex));
		}

		[TestMethod]
		public void DeletePlan_OneGoneAlready_IsNoFailure_ASignedOneIsRefusedInTheProgramsWords() {
			(B.TreatPlan treatPlan,B.TreatPlan _)=_kit.Open(B.TreatPlanStatus.Saved);
			_kit.Api.Serve(ApiOperations.DeleteTreatPlan,call => {
				_kit.Api.Documents.Remove("/treatplans/"+call.Values[0]);
				return null;
			},call => "/treatplans/"+call.Values[0]);
			_kit.Api.RefusalNext=Refused(409,"plan_signed","Clear the signature first.");
			Assert.AreEqual("Clear the signature first.",B.TreatPlans.DeleteSaved(treatPlan));
			_kit.TakeRequests();
			Assert.AreEqual("",B.TreatPlans.DeleteSaved(treatPlan));
			_kit.AssertRequests("GET /treatplans/61","DELETE /treatplans/61");
			_kit.Api.Documents["/treatplans/62"]=new JsonObject();//the fake answers 404 for a plan path only while it knows one
			B.TreatPlans.Delete(treatPlan);
			_kit.AssertRequests("GET /treatplans/61");
		}

		[TestMethod]
		public void Priorities_OfOnePlan_AndOfSeveralFromTheChart() {
			_kit.ServeInStep(ApiOperations.SetTreatPlanPriorities,isChanged:true);
			B.TreatPlans.SetPriorityForProcs(MakePlan(B.TreatPlanStatus.Active),88,new List<long> { 41,42 },1);
			AssertJson("{'PatNum':5,'Priority':88,'Plans':[{'TreatPlanNum':61,'ProcNums':[41,42]}]}",_kit.GetBody());
			B.TreatPlanAttaches.UpdatePriorities(new List<B.TreatPlanAttach> { new B.TreatPlanAttach { TreatPlanNum=61,ProcNum=41 },
				new B.TreatPlanAttach { TreatPlanNum=62,ProcNum=41 },new B.TreatPlanAttach { TreatPlanNum=61,ProcNum=43 } },5);
			AssertJson("{'PatNum':5,'Priority':null,'Plans':[{'TreatPlanNum':61,'ProcNums':[41,43]},{'TreatPlanNum':62,'ProcNums':[41]}]}",_kit.GetBody());
			_kit.AssertRequests("POST /treatplans/Priorities","POST /treatplans/Priorities");
			B.TreatPlans.SetPriorityForProcs(MakePlan(B.TreatPlanStatus.Active),88,new List<long>(),1);
			_kit.AssertRequests();
		}
		#endregion An active or inactive plan

		#region The note
		[TestMethod]
		public void Note_AloneIsSaved_AndNothingWhenItIsStoredAlready() {
			_kit.Open(B.TreatPlanStatus.Active);
			_kit.ServePlan(ApiOperations.UpdateTreatPlan);
			Assert.AreEqual("",B.TreatPlans.UpdateNote(PLAN,"New note."));
			AssertJson("{'Note':'New note.'}",_kit.GetBody());
			_kit.AssertRequests("GET /treatplans/61","PUT /treatplans/61");
			Assert.AreEqual("",B.TreatPlans.UpdateNote(PLAN,"New note."));
			_kit.AssertRequests("GET /treatplans/61");
		}

		///<summary>The patient signs on a tablet between the read and the save: the signature is never made invalid.</summary>
		[TestMethod]
		public void Note_SignedMeanwhile_IsNotChanged() {
			_kit.Open(B.TreatPlanStatus.Saved);
			_kit.ServePlan(ApiOperations.UpdateTreatPlan);
			_kit.Api.ActionBeforeWrite=() => _kit.Change("Signature","c2lnbmVk");
			string problem=TreatPlanSaves.SaveNote(PLAN,"New note.",x => B.TreatPlanSigning.IsSigned(x) ? "Signed." : "");
			Assert.AreEqual("Signed.",problem);
			_kit.AssertRequests("GET /treatplans/61","PUT /treatplans/61","GET /treatplans/61");
			StringAssert.Contains(B.TreatPlans.UpdateNote(PLAN,"New note."),"was signed while its note was open here");
			Assert.AreEqual("Two crowns.\r\nSecond line.",_kit.GetStored().Note);
		}

		[TestMethod]
		public void DefaultNote_IsCounted_ThenReplaced() {
			_kit.Api.Serve(ApiOperations.ReplaceTreatPlanNotes,call => new JsonObject { ["Count"]=12 });
			Assert.AreEqual(12,TreatPlanSaves.CountNotes("Old."));
			AssertJson("{'NoteOld':'Old.','CountOnly':true}",_kit.GetBody());
			TreatPlanSaves.ReplaceNotes("Old.","New.");
			AssertJson("{'NoteOld':'Old.','NoteNew':'New.'}",_kit.GetBody());
		}
		#endregion The note

		#region Saved plans
		///<summary>What the user sees is what is saved: the rows in the grid's order, words and amounts as shown, no subtotal.</summary>
		[TestMethod]
		public void SaveTp_SendsTheRowsAsShown_InTheirOrder() {
			_kit.Open(B.TreatPlanStatus.Active);
			_kit.ServeNewPlan(ApiOperations.SaveTreatPlan,B.TreatPlanStatus.Saved,(call,jsonObject) => jsonObject["Heading"]=call.Body["Heading"]!.DeepClone());
			B.TreatPlan treatPlan=new B.TreatPlan { PatNum=5,Heading="Option A (2)",Note="Two crowns.",DateTP=new DateTime(2026,12,23) };
			List<B.ProcTP> listProcTPs=new List<B.ProcTP> {
				new B.ProcTP { ProcNumOrig=42,Descript="Crown",FeeAmt=1234.5,PriInsAmt=61.725,SecInsAmt=0,Discount=10,PatAmt=1172.775,Prognosis="Good",Dx="Caries",ProcAbbr="Crn",
					FeeAllowed=-1,TaxAmt=3.1,ProvNum=2,DateTP=new DateTime(2026,12,1),ClinicNum=3,CatPercUCR=1300 },
				null!,//a subtotal row
				new B.ProcTP { ProcNumOrig=41,Descript="Filling",FeeAllowed=80 },
			};
			long treatPlanNum=B.TreatPlans.CreateArchivedTreatPlan(treatPlan,new B.Patient { PatNum=5 },listProcTPs,new List<B.TreatPlanAttach>(),PLAN);
			AssertJson("{'DateTP':'2026-12-23','Heading':'Option A (2)','Rows':["
				+"{'CatPercUCR':1300,'ClinicNum':3,'DateTP':'2026-12-01','Descript':'Crown','Discount':10,'Dx':'Caries','FeeAllowed':-1,'FeeAmt':1234.5,'PatAmt':1172.775,"
				+"'PriInsAmt':61.725,'ProcAbbr':'Crn','ProcNum':42,'Prognosis':'Good','ProvNum':2,'SecInsAmt':0,'TaxAmt':3.1},"
				+"{'CatPercUCR':0,'ClinicNum':0,'DateTP':'0001-01-01','Descript':'Filling','Discount':0,'Dx':'','FeeAllowed':80,'FeeAmt':0,'PatAmt':0,'PriInsAmt':0,'ProcAbbr':'',"
				+"'ProcNum':41,'Prognosis':'','ProvNum':0,'SecInsAmt':0,'TaxAmt':0}]}",_kit.GetBody());
			_kit.AssertRequests("POST /treatplans/61/Save");
			Assert.AreEqual(901,treatPlanNum);
			Assert.AreEqual(901,treatPlan.TreatPlanNum);
			Assert.AreEqual(B.TreatPlanStatus.Saved,treatPlan.TPStatus);
		}

		///<summary>Only a subtotal selected: a plan without rows, as the program saves it, never all the plan's rows.</summary>
		[TestMethod]
		public void SaveTp_NoRow_IsAnEmptyPlan() {
			_kit.ServeNewPlan(ApiOperations.SaveTreatPlan,B.TreatPlanStatus.Saved,(call,jsonObject) => { });
			B.TreatPlans.CreateArchivedTreatPlan(MakePlan(B.TreatPlanStatus.Saved),new B.Patient { PatNum=5 },new List<B.ProcTP> { null! },new List<B.TreatPlanAttach>(),PLAN);
			JsonObject body=_kit.GetBody();
			Assert.AreEqual(MakePlan(B.TreatPlanStatus.Saved).DateTP.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture),(string?)body["DateTP"]);
			body.Remove("DateTP");
			AssertJson("{'Heading':'Option A','ProcNums':[]}",body);
		}

		///<summary>The API takes up to 10,000 procedures, and the program has no limit of its own.</summary>
		[TestMethod]
		public void SaveTp_MoreThanAThousandRows_IsOneSave() {
			_kit.ServeNewPlan(ApiOperations.SaveTreatPlan,B.TreatPlanStatus.Saved,(call,jsonObject) => { });
			B.TreatPlans.CreateArchivedTreatPlan(MakePlan(B.TreatPlanStatus.Saved),new B.Patient { PatNum=5 },
				Enumerable.Range(1,1500).Select(x => new B.ProcTP { ProcNumOrig=x,Descript="Filling" }).ToList(),new List<B.TreatPlanAttach>(),PLAN);
			Assert.AreEqual(1500,_kit.GetBody()["Rows"]!.AsArray().Count);
			_kit.AssertRequests("POST /treatplans/61/Save");
		}

		[TestMethod]
		public void SavedPlan_SendsWhatChanged_NothingWhenNothingDid() {
			(B.TreatPlan treatPlan,B.TreatPlan treatPlanOld)=_kit.Open(B.TreatPlanStatus.Saved,x => x.DocNum=9);
			_kit.ServePlan(ApiOperations.UpdateTreatPlan);
			Assert.IsFalse(TreatPlanSaves.SaveSaved(treatPlan,treatPlanOld));
			_kit.AssertRequests();
			treatPlan.DateTP=new DateTime(2026,12,5);
			treatPlan.DocNum=0;
			treatPlan.UserNumPresenter=0;
			treatPlan.ResponsParty=6;
			TreatPlanSaves.SaveSaved(treatPlan,treatPlanOld);
			AssertJson("{'DateTP':'2026-12-05','ResponsParty':6,'DocNum':null,'UserNumPresenter':null}",_kit.GetBody());
			_kit.AssertRequests("GET /treatplans/61","PUT /treatplans/61");
			Assert.IsTrue(TreatPlanSaves.SaveSaved(treatPlan,treatPlanOld));//Save again after a lost answer: stored already
			_kit.AssertRequests("GET /treatplans/61");
		}

		[TestMethod]
		public void SavedPlan_SignatureCleared_InTheSameSave() {
			(B.TreatPlan treatPlan,B.TreatPlan treatPlanOld)=_kit.Open(B.TreatPlanStatus.Saved,x => { x.Signature="c2lnbmVk"; x.SignatureText="Jane Sample"; });
			_kit.ServePlan(ApiOperations.UpdateTreatPlan,(call,jsonObject) => { jsonObject["Signature"]=""; jsonObject["SignatureText"]=""; });
			treatPlan.Signature="";
			treatPlan.SignatureText="";
			treatPlan.Heading="Option C";
			TreatPlanSaves.SaveSaved(treatPlan,treatPlanOld);
			AssertJson("{'Heading':'Option C','ClearSignatures':true}",_kit.GetBody());
		}

		[TestMethod]
		public void SavedPlan_SignedMeanwhileOrDeleted_IsToldInTheProgramsWords_AndNothingIsSent() {
			(B.TreatPlan treatPlan,B.TreatPlan treatPlanOld)=_kit.Open(B.TreatPlanStatus.Saved);
			_kit.ServePlan(ApiOperations.UpdateTreatPlan);
			treatPlan.Heading="Mine";
			_kit.Change("Signature","c2lnbmVk");
			ApiException ex=Assert.ThrowsExactly<ApiException>(() => TreatPlanSaves.SaveSaved(treatPlan,treatPlanOld));
			StringAssert.StartsWith(TreatPlanCalls.GetUserText(ex),"This treatment plan was signed, or its signature was cleared, while it was open here");
			_kit.Change("Signature","");
			_kit.Change("Heading","Another's");
			Assert.Throws<ApiPreconditionFailedException>(() => TreatPlanSaves.SaveSaved(treatPlan,treatPlanOld));
			_kit.Api.Documents.Clear();
			ex=Assert.ThrowsExactly<ApiException>(() => TreatPlanSaves.SaveSaved(treatPlan,treatPlanOld));
			StringAssert.StartsWith(TreatPlanCalls.GetUserText(ex),"This treatment plan was deleted by someone else");
			Assert.IsFalse(_kit.TakeRequests().Any(x => x.StartsWith("PUT",StringComparison.Ordinal)));
		}

		[TestMethod]
		public void SavedRow_SendsWhatChanged_AndIsDeleted() {
			B.ProcTP procTPOld=new B.ProcTP { ProcTPNum=71,TreatPlanNum=PLAN,PatNum=5,ProcNumOrig=41,ToothNumTP="3",Surf="MO",ProcCode="Z0001",Descript="Filling",FeeAmt=100,PatAmt=40,
				Prognosis="",Dx="",ProcAbbr="",FeeAllowed=-1 };
			_kit.Api.Documents["/proctps/71"]=ApiRowValues.ToJson(ApiRowTables.Get<B.ProcTP>(),procTPOld);
			_kit.Api.Serve(ApiRowTables.Get<B.ProcTP>().Update!,call => _kit.Api.Documents["/proctps/71"].DeepClone(),call => "/proctps/71");
			_kit.Api.Serve(ApiRowTables.Get<B.ProcTP>().Delete!,call => null,call => "/proctps/71");
			B.ProcTP procTP=procTPOld.Copy();
			procTP.FeeAmt=110.25;
			procTP.FeeAllowed=90;
			procTP.Priority=88;
			Assert.IsFalse(TreatPlanSaves.SaveRow(procTPOld.Copy(),procTPOld));
			_kit.AssertRequests();
			procTP.ProcCode="D0123456789012345678";//longer than its column: cut, as the database cuts what the program writes
			Assert.IsTrue(TreatPlanSaves.SaveRow(procTP,procTPOld));
			AssertJson("{'Priority':88,'ProcCode':'D01234567890123','FeeAmt':110.25,'FeeAllowed':90}",_kit.GetBody());
			_kit.AssertRequests("GET /proctps/71","PUT /proctps/71");
			_kit.Api.RefusalNext=Refused(409,"plan_signed","Clear the signature first.");
			Assert.AreEqual("Clear the signature first.",TreatPlanCalls.GetUserText(Assert.ThrowsExactly<ApiException>(() => TreatPlanSaves.SaveRow(procTP,procTPOld))));
			_kit.TakeRequests();
			B.ProcTPs.Delete(procTPOld);
			_kit.AssertRequests("GET /proctps/71","DELETE /proctps/71");
			_kit.Api.Documents.Clear();
			Assert.IsFalse(TreatPlanSaves.DeleteRow(procTPOld),"Gone already.");
			_kit.AssertRequests("GET /proctps/71");
		}

		///<summary>The row of a saved plan, saved as it was and deleted when it was gone already: the windows close, and the Audit Trail has no line of what they didn't do. It would go to the database.</summary>
		[TestMethod]
		public void SavedRow_NothingDone_LeavesNoLine() {
			//as the boxes of a window that was not filled have it
			B.ProcTP procTP=new B.ProcTP { ProcTPNum=71,TreatPlanNum=PLAN,PatNum=5,ProcNumOrig=41,ToothNumTP="",Surf="",ProcCode="",Descript="",Prognosis="",Dx="",ProcAbbr="",FeeAllowed=-1 };
			_kit.Api.Delete("/proctps/71");//else the stand-in looks for the row in a scratch database, which the guard sees too
			WindowRig.Run(() => {
				foreach(string button in new[] { "butSave_Click","butDelete_Click" }) {
					using OpenPmsDental.FormProcTPEdit formProcTPEdit=new OpenPmsDental.FormProcTPEdit(procTP,DateTime.Today,false);
					using(DataConnectionBase.DatabaseGuard.Scope scope=DataConnectionBase.DatabaseGuard.On()) {
						WindowRig.Call(formProcTPEdit,button);
						CollectionAssert.AreEqual(new string[0],scope.Refusals,button);
					}
					Assert.AreEqual(System.Windows.Forms.DialogResult.OK,formProcTPEdit.DialogResult,button);
				}
			});
			_kit.AssertRequests("GET /proctps/71");//the delete looks whether it is still there
			string source=ApiAreaTests.ReadSource("OpenPmsDental","Forms","FormTreatPlanEdit.cs");
			int index=source.IndexOf("if(TreatPlanCalls.IsOn()) {//MA-ROUTE-TP: the API writes the log lines",StringComparison.Ordinal);
			Assert.IsFalse(source.Substring(index,source.IndexOf("TreatPlans.Update(",index,StringComparison.Ordinal)-index).Contains("MakeLogEntry"));
			Assert.IsFalse(ApiAreaTests.ReadSource("OpenPmsDental","Forms","FormTPsign.Routed.cs").Contains("MakeLogEntry"));
		}
		#endregion Saved plans

		#region Database maintenance
		[TestMethod]
		public void Maintenance_TheFixes_RunInTheApi() {
			_kit.Api.Serve(ApiOperations.RunTreatPlansMaintenanceCheck,call => new JsonObject { ["Check"]=call.Body["Check"]!.DeepClone(),["Mode"]="Fix",["NumberFound"]=2,
				["Log"]="Fixed: 2\r\n" });
			Assert.AreEqual("Fixed: 2\r\n",B.DatabaseMaintenances.TreatPlansInvalid(false,B.DbmMode.Fix));
			AssertJson("{'Check':'TreatPlansInvalid','Mode':'Fix','Verbose':false}",_kit.GetBody());
			B.DatabaseMaintenances.TreatPlanAttachDuplicateProc(true,B.DbmMode.Fix);
			AssertJson("{'Check':'TreatPlanAttachDuplicateProc','Mode':'Fix','Verbose':true}",_kit.GetBody());
			B.DatabaseMaintenances.TreatPlanOrphanedProcTps(false,B.DbmMode.Fix);
			Assert.AreEqual("TreatPlanOrphanedProcTps",(string?)_kit.GetBody()["Check"]);
			Assert.AreEqual("Fixed: 2",B.DatabaseMaintenances.CreateMissingActiveTPs(Procs(41)));
			Assert.AreEqual("CreateMissingActiveTPs",(string?)_kit.GetBody()["Check"]);
			_kit.Api.RefusalNext=Refused(403,"forbidden","Synthetic.");
			StringAssert.StartsWith(B.DatabaseMaintenances.TreatPlansInvalid(false,B.DbmMode.Fix),"TreatPlansInvalid: not fixed: ");
		}
		#endregion Database maintenance
	}
}
