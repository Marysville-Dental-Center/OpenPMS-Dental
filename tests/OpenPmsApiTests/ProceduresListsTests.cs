// MA-ROUTE-PROC (docs/specs/api-procedures.md, 3.9 to 3.13 and 4.4 to 4.5): notes and their signatures, group notes, multi-visit groups, orthodontic cases,
// procedure codes, code groups and the imports of codes through the OpenPMS API against the fake one. No database exists in this suite. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;
using static OpenPmsApi.Tests.ProceduresApiKit;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ProceduresListsTests {
		private ProceduresApiKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new ProceduresApiKit();
		}

		[TestCleanup]
		public void TestCleanup() {
			_kit.Dispose();
		}

		#region Notes
		private static JsonObject MakeNote(long procNum,string note) {
			return new JsonObject { ["ProcNoteNum"]=71,["ProcNum"]=procNum,["PatNum"]=5,["Note"]=note,["UserNum"]=7,["Signature"]="",["SigIsTopaz"]=false };
		}

		private void ServeNote(Action<FakeSetupListsApi.Call>? action=null) {
			_kit.Api.Serve(ApiOperations.SaveProcedureNote,call => {
				action?.Invoke(call);
				return new JsonObject { ["Saved"]=true,["ProcNote"]=MakeNote(long.Parse(call.Values[0]),(string)call.Body["Note"]!) };
			});
		}

		[TestMethod]
		public void NoteInTheRow_IsOneRequest_WithTheNoteItWasTypedOver() {
			ServeNote();
			B.ProcNoteSaveResult result=B.ProcNoteEditing.Save(41,new B.ProcNote { ProcNoteNum=70,Note="Old." },"New words.",7,isAuditMode:false);
			Assert.AreEqual(B.ProcNoteSaveStatus.Saved,result.Status);
			Assert.AreEqual("New words.",result.Procedure.Note);
			Assert.AreEqual(5,result.Procedure.PatNum);
			AssertJson("{'ConfirmSignaturesCleared':true,'Note':'New words.','ProcNoteNumSeen':70}",_kit.GetBody());
			_kit.AssertRequests("POST /procedurelogs/41/Note");
			//Audit mode is this window's alone.
			Assert.AreEqual(B.ProcNoteSaveStatus.Refused,B.ProcNoteEditing.Save(41,null,"New words.",7,isAuditMode:true).Status);
			_kit.AssertRequests();
		}

		///<summary>The Chart says "not saved" after a refusal, and "may have been saved" after a save whose answer was lost.</summary>
		[TestMethod]
		[Timeout(120000)]
		public void NoteInTheRow_TellsARefusalFromALostAnswer() {
			_kit.Api.Serve(ApiOperations.SaveProcedureNote,call => throw new FakeSetupListsApi.Refusal(403,"permission_denied","You may not do this."));
			B.ProcNoteSaveResult result=B.ProcNoteEditing.Save(41,null,"New words.",7,isAuditMode:false);
			Assert.AreEqual((B.ProcNoteSaveStatus.Refused,false),(result.Status,result.IsMaybeSaved));
			_kit.Server.FuncRaw=x => x.Method=="GET" ? null : new FakeRawAnswer { IsAnswerLost=true };
			result=B.ProcNoteEditing.Save(41,null,"New words.",7,isAuditMode:false);
			Assert.AreEqual((B.ProcNoteSaveStatus.Refused,true),(result.Status,result.IsMaybeSaved));
		}

		[TestMethod]
		public void NoteInTheRow_ANewerNote_OpensTheMergeWindow_AndTheChoiceIsSent() {
			ProcedureNotesApi.FuncReadNewestOverride=x => new B.ProcNote { ProcNoteNum=72,ProcNum=x,Note="Theirs." };
			ServeNote(call => {
				if(call.Body["MergeChoice"]==null) {
					throw Question("note_merge","This procedure's note was changed by another user.",("ProcNoteNum",72));
				}
			});
			B.ProcNoteSaveResult result=B.ProcNoteEditing.Save(41,new B.ProcNote { ProcNoteNum=70 },"Mine.",7,isAuditMode:false);
			Assert.AreEqual(B.ProcNoteSaveStatus.MergeNeeded,result.Status);
			Assert.AreEqual("Theirs.",result.ProcNoteNewer.Note);
			result=B.ProcNoteEditing.Save(41,result.ProcNoteNewer,"Theirs. Mine.",7,isAuditMode:false,new ProcNoteMergeSent(70,72,B.ProcNoteMergeChoice.SaveMerged));
			Assert.AreEqual(B.ProcNoteSaveStatus.Saved,result.Status);
			JsonObject body=_kit.GetBody();
			Assert.AreEqual("SaveMerged|Theirs. Mine.",(string?)body["MergeChoice"]+"|"+(string?)body["NoteMerged"]);
			Assert.AreEqual("70|72",body["ProcNoteNumSeen"]!.ToJsonString()+"|"+body["ProcNoteNumMerged"]!.ToJsonString());
		}

		[TestMethod]
		public void NoteInTheRow_ARefusal_IsReturned_NeverThrown() {
			ServeNote();
			foreach((int status,string code,B.ProcNoteSaveStatus procNoteSaveStatus,string reason) in new[] {
				(403,"note_of_other_user",B.ProcNoteSaveStatus.Refused,"Only the note's own user may change it."),
				(404,"not_found",B.ProcNoteSaveStatus.Deleted,"The procedure was deleted by another user."),
				(400,"note_too_long",B.ProcNoteSaveStatus.Invalid,"The note is too long.") })
			{
				_kit.Api.RefusalNext=Refused(status,code,reason);
				B.ProcNoteSaveResult result=B.ProcNoteEditing.Save(41,null,"New words.",7,isAuditMode:false);
				Assert.AreEqual(procNoteSaveStatus,result.Status,code);
				Assert.AreEqual(reason,result.Reason);
				_kit.AssertNotLogged("New words.");
			}
		}

		[TestMethod]
		public void AppendToALockedNote_SendsTheTextAlone() {
			ServeNote();
			ProcedureNotesApi.Append(new object(),41,"Added.",null);
			AssertJson("{'AppendNote':true,'Note':'Added.'}",_kit.GetBody());
		}

		[TestMethod]
		public void SignNote_SealsEachNoteWithItsOwnKey_AndSaysWhyOneWasNot() {
			foreach(long procNum in new[] { 41L,42L }) {
				_kit.Api.Documents["/procedurelogs/"+procNum+"/SignatureKey"]=new JsonObject { ["ProcNoteNum"]=procNum+30,["KeyText"]="key of "+procNum };
			}
			_kit.Api.Serve(ApiOperations.SignProcedureNotes,call => new JsonObject { ["Signed"]=new JsonArray(MakeNote(41,"")),["Skipped"]=new JsonArray(
				new JsonObject { ["ProcNum"]=42,["Reason"]="Signed",["Detail"]="The note is signed already." }) });
			List<B.ProcNoteSignResult> listResults=B.ProcNoteEditing.Sign(new List<long> { 41,42,43,44 },B.Security.CurUser,x => ("sealed: "+x,true),x => x==44);
			AssertJson("{'ProcNums':[41,42],'Signatures':[{'ProcNoteNum':71,'ProcNum':41,'SigIsTopaz':true,'Signature':'sealed: key of 41'},"
				+"{'ProcNoteNum':72,'ProcNum':42,'SigIsTopaz':true,'Signature':'sealed: key of 42'}]}",_kit.GetBody());
			CollectionAssert.AreEqual(new[] { "41 True ","42 False The note is signed already.","43 False The procedure was deleted by another user.",
				"44 False The note has unsaved changes in its row: save them first." },
				listResults.Select(x => x.ProcNum+" "+x.IsSigned+" "+x.Reason).ToArray());
			//Another user signs only once they signed in with Change User (ProceduresSignerTests).
			_kit.TakeRequests();
			Assert.IsFalse(B.ProcNoteEditing.Sign(new List<long> { 41 },new B.Userod { UserNum=8 },x => ("x",false),x => false)[0].IsSigned);
			_kit.AssertRequests();
		}
		#endregion Notes

		#region Group notes and multi-visit groups
		private void ServeGroupNotes(Action<FakeSetupListsApi.Call>? action=null) {
			JsonObject Answer(FakeSetupListsApi.Call call,long procNum) {
				action?.Invoke(call);
				return new JsonObject { ["ProcNum"]=procNum,["PatNum"]=5,["ProvNum"]=2,["ProcDate"]="2026-12-20",["Note"]=call.Body["Note"]?.DeepClone()??"",["UserNum"]=7,
					["IsSigned"]=call.Body["Signature"]!=null,["ProcNums"]=call.Body["ProcNums"]?.DeepClone()??new JsonArray() };
			}
			_kit.Api.Serve(ApiOperations.CreateProcedureGroupNote,call => Answer(call,51));
			_kit.Api.Serve(ApiOperations.UpdateProcedureGroupNote,call => Answer(call,long.Parse(call.Values[0])));
		}

		[TestMethod]
		public void GroupNote_IsStoredAtItsWindowsSave_WithItsProcedures() {
			ServeGroupNotes();
			B.Procedure procedureGroup=MakeProcedure(ProcedureSaves.PROCNUM_UNSAVED,x => { x.Note="For both."; x.ProcDate=new DateTime(2026,12,20); });
			GroupNotesApi.Create(procedureGroup,new List<long> { 41,42 },new List<long>(),false,null);
			AssertJson("{'ClinicNum':3,'Note':'For both.','PatNum':5,'ProcDate':'2026-12-20','ProcNums':[41,42],'ProcNumsJoined':[],'ProvNum':2}",_kit.GetBody());
			Assert.AreEqual(51,procedureGroup.ProcNum);
			Assert.AreEqual(7,procedureGroup.UserNum);
			//Changed afterwards.
			_kit.TakeRequests();
			GroupNotesApi.Save(procedureGroup,new GroupNoteSave(),null);
			_kit.AssertRequests();
			GroupNotesApi.Save(procedureGroup,new GroupNoteSave { Note="For one.",ProcNums=new List<long> { 41 },ProcNoteNumSeen=71,IsSignatureClearedConfirmed=true },null);
			AssertJson("{'ConfirmSignaturesCleared':true,'Note':'For one.','ProcNoteNumSeen':71,'ProcNums':[41]}",_kit.GetBody());
			Assert.AreEqual("For one.",procedureGroup.Note);
			_kit.AssertRequests("POST /procedurelogs/51/GroupNote");
		}

		[TestMethod]
		public void GroupNote_DeleteAndInvalidate_FollowTheRow() {
			_kit.Store(MakeProcedure(51));
			_kit.Api.Serve(ApiOperations.DeleteProcedureGroupNote,call => null,call => "/procedurelogs/"+call.Values[0]);
			GroupNotesApi.Delete(51,isInvalidating:false);
			GroupNotesApi.Delete(51,isInvalidating:true);
			_kit.AssertRequests("GET /procedurelogs/51","DELETE /procedurelogs/51/GroupNote","GET /procedurelogs/51","DELETE /procedurelogs/51/GroupNote?Invalidate=true");
		}

		[TestMethod]
		public void MultiVisitGroups_AreMadeAndEnded_AndThisComputersCacheFollows() {
			foreach(ApiOperation apiOperation in new[] { ApiOperations.GroupProcMultiVisits,ApiOperations.UngroupProcMultiVisits }) {
				_kit.Api.Serve(apiOperation,call => new JsonObject { ["Items"]=new JsonArray() });
			}
			B.ProcMultiVisits.CreateGroup(new List<B.Procedure> { MakeProcedure(41),MakeProcedure(42) });
			AssertJson("{'ProcNums':[41,42]}",_kit.GetBody());
			GroupNotesApi.Ungroup(new List<long> { 41 });
			AssertJson("{'ProcNums':[41]}",_kit.GetBody());
			_kit.AssertRequests("POST /procmultivisits/Group","POST /procmultivisits/Ungroup");
			Assert.AreEqual(2,_kit.CountMultiVisitsRefreshed);
		}
		#endregion Group notes and multi-visit groups

		#region Orthodontic cases
		[TestMethod]
		public void OrthoCase_IsOneSave_WithItsScheduleAndLinks() {
			_kit.Api.Serve(ApiOperations.SaveOrthoCase,call => {
				JsonObject jsonObject=new JsonObject { ["OrthoCaseNum"]=call.Body["OrthoCaseNum"]?.DeepClone()??61,["PatNum"]=5,["IsActive"]=true };
				foreach(string column in new[] { "Fee","FeeInsPrimary","FeeInsSecondary","FeePat","BandingDate","DebondDateExpected","IsTransfer" }) {
					jsonObject[column]=call.Body[column]?.DeepClone();
				}
				_kit.Api.Documents["/orthocases/61"]=jsonObject;
				return jsonObject.DeepClone();
			},call => call.Body["OrthoCaseNum"]==null ? "" : "/orthocases/61");
			B.OrthoCase orthoCase=new B.OrthoCase { PatNum=5,Fee=5000,FeeInsPrimary=1500,FeePat=3500,BandingDate=new DateTime(2026,12,1),
				DebondDateExpected=new DateTime(2028,12,1) };
			OrthoCaseSave orthoCaseSave=new OrthoCaseSave { BandingAmount=1000,AllVisitsAmount=3000,VisitAmount=125,DebondAmount=1000,BandingProcNum=41 };
			OrthoCasesApi.Save(orthoCase,null,orthoCaseSave);
			Assert.AreEqual(61,orthoCase.OrthoCaseNum);
			Assert.IsTrue(orthoCase.IsActive);
			B.OrthoCase orthoCaseOld=orthoCase.Copy();
			orthoCase.Fee=5100;
			orthoCaseSave.DetachedProcNums.Add(43);
			OrthoCasesApi.Save(orthoCase,orthoCaseOld,orthoCaseSave);
			JsonObject body=_kit.GetBody();
			Assert.AreEqual("5100|61|[43]|1000|3000|125|1000|41",string.Join("|",new[] { "Fee","OrthoCaseNum","DetachedProcNums","BandingAmount","AllVisitsAmount","VisitAmount",
				"DebondAmount","BandingProcNum" }.Select(x => body[x]!.ToJsonString())));
			_kit.AssertRequests("POST /orthocases/Save","GET /orthocases/61","POST /orthocases/Save");
			//Someone else changed the fees since: never overwritten.
			orthoCaseOld=orthoCase.Copy();
			_kit.Api.Documents["/orthocases/61"]["FeePat"]=1;
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => OrthoCasesApi.Save(orthoCase,orthoCaseOld,orthoCaseSave));
			_kit.AssertRequests("GET /orthocases/61");
			_kit.Api.Serve(ApiOperations.ActivateOrthoCase,call => new JsonObject { ["OrthoCase"]=_kit.Api.Documents["/orthocases/61"].DeepClone(),
				["Warnings"]=new JsonArray("Look at the claims.") });
			CollectionAssert.AreEqual(new List<string> { "Look at the claims." },OrthoCasesApi.Activate(orthoCase));
			_kit.Api.Serve(ApiOperations.DeleteOrthoCase,call => null,call => "/orthocases/"+call.Values[0]);
			OrthoCasesApi.Delete(61);
			_kit.AssertRequests("POST /orthocases/61/Activate","GET /orthocases/61","DELETE /orthocases/61");
		}
		#endregion Orthodontic cases

		#region Procedure codes
		[TestMethod]
		public void ProcedureCode_AddedAndChanged() {
			B.ProcedureCode procedureCode=new B.ProcedureCode { ProcCode="Z0001",Descript="Example",AbbrDesc="Ex",ProcTime="/X/",ProcCat=12 };
			long codeNum=B.ProcedureCodes.Insert(procedureCode);
			Assert.AreEqual(codeNum,procedureCode.CodeNum);
			B.ProcedureCode procedureCodeOld=procedureCode.Copy();
			procedureCode.Descript="Example changed";
			_kit.TakeRequests();
			Assert.IsTrue(B.ProcedureCodes.Update(procedureCode,procedureCodeOld));
			_kit.AssertRequests("GET /procedurecodes/"+codeNum,"PUT /procedurecodes/"+codeNum);
			Assert.AreEqual("Example changed",(string?)_kit.Rows.Get(ApiRowTables.Get<B.ProcedureCode>(),codeNum)!["Descript"]);
			Assert.AreEqual("Z0001",(string?)_kit.Rows.Get(ApiRowTables.Get<B.ProcedureCode>(),codeNum)!["ProcCode"]);
			procedureCodeOld=procedureCode.Copy();
			Assert.IsFalse(B.ProcedureCodes.Update(procedureCode,procedureCodeOld));
			_kit.AssertRequests();
		}

		[TestMethod]
		public void ProviderNotes_AndCodeGroups_AreRowsAndAList() {
			B.ProcCodeNote procCodeNote=new B.ProcCodeNote { CodeNum=31,ProvNum=2,Note="Words.",ProcTime="/X/",ProcStatus=B.ProcStat.C };
			long procCodeNoteNum=B.ProcCodeNotes.Insert(procCodeNote);
			Assert.AreEqual("Words.",(string?)_kit.Rows.Get(ApiRowTables.Get<B.ProcCodeNote>(),procCodeNoteNum)!["Note"]);
			B.ProcCodeNotes.Delete(procCodeNoteNum);
			Assert.IsNull(_kit.Rows.Get(ApiRowTables.Get<B.ProcCodeNote>(),procCodeNoteNum));
			List<B.CodeGroup> listCodeGroupsOld=new List<B.CodeGroup>();
			List<B.CodeGroup> listCodeGroups=new List<B.CodeGroup> { new B.CodeGroup { GroupName="Exams",ProcCodes="Z0001",ItemOrder=0 },
				new B.CodeGroup { GroupName="Films",ProcCodes="Z0002",ItemOrder=1 } };
			Assert.IsTrue(B.CodeGroups.Sync(listCodeGroups,listCodeGroupsOld));
			CollectionAssert.AreEqual(new[] { "Exams","Films" },_kit.Rows.GetAll(ApiRowTables.Get<B.CodeGroup>()).Select(x => (string?)x["GroupName"]).ToArray());
		}

		[TestMethod]
		public void CodeGroupReset_AndClearTCodes() {
			_kit.Api.Serve(ApiOperations.ResetCodeGroups,call => (bool)call.Body["KeepUnmatched"]! ? new JsonObject { ["CountBenefitsRepointed"]=1,["CountCreated"]=20,
				["CountDeleted"]=3,["CountKeptRetired"]=2,["CountProcCodesKept"]=4 } : throw Refused(409,"unmatched_groups","Benefits use a group."));
			Assert.IsFalse(B.CodeGroupResets.Reset(B.EnumDentalCodeSystem.CDT,doKeepUnmatched:false).IsDone);
			B.CodeGroupResetResult codeGroupResetResult=B.CodeGroupResets.Reset(B.EnumDentalCodeSystem.CDT,doKeepUnmatched:true);
			AssertJson("{'CodeSystem':'CDT','KeepUnmatched':true}",_kit.GetBody());
			Assert.IsTrue(codeGroupResetResult.IsDone);
			Assert.AreEqual("1|20|3|2|4",codeGroupResetResult.CountBenefitsRepointed+"|"+codeGroupResetResult.CountCreated+"|"+codeGroupResetResult.CountDeleted+"|"
				+codeGroupResetResult.CountKeptRetired+"|"+codeGroupResetResult.CountProcCodesKept);
			_kit.TakeRequests();
			_kit.Api.Serve(ApiOperations.ClearTCodes,call => new JsonObject { ["CountDeleted"]=1,["CountMoved"]=2 });
			B.ProcedureCodes.TcodesClear();
			_kit.AssertRequests("POST /procedurecodes/ClearTCodes");
		}

		[TestMethod]
		public void Import_LeavesOutTheRowsTheApiRefuses_AndSendsTheGoodOnes() {
			_kit.Api.Serve(ApiOperations.ApplyProcedureCodeImport,call => {
				JsonArray jsonArray=call.Body["Adds"]!.AsArray();
				List<int> listBad=Enumerable.Range(0,jsonArray.Count).Where(x => ((string)jsonArray[x]!["Code"]!["ProcCode"]!).StartsWith("BAD")).ToList();
				if(listBad.Count>0) {
					throw new FakeSetupListsApi.Refusal(400,"validation_failed","The request is not valid",x => x["errors"]=new JsonArray(listBad.Select(y => (JsonNode?)new JsonObject {
						["field"]="Adds["+y+"].Code.ProcCode",["code"]="invalid",["message"]="This code cannot be used." }).ToArray()));
				}
				return new JsonObject { ["CategoriesCreated"]=new JsonArray(),["CountAbbrsFilled"]=0,["CountAdded"]=jsonArray.Count,["CountDescriptionsUpdated"]=1,
					["CountMovedToObsolete"]=0,["CountSkipped"]=0,["CountUpdated"]=0 };
			});
			B.ProcCodeImportPlan procCodeImportPlan=new B.ProcCodeImportPlan { CodeSystem=B.EnumDentalCodeSystem.CDT };
			foreach(string procCode in new[] { "BAD01","Z0001","BAD02","Z0002" }) {
				procCodeImportPlan.ListAdds.Add(new B.ProcCodeImportAdd { ProcedureCode=new B.ProcedureCode { ProcCode=procCode,Descript="Example",ProcTime="/X/" },CategoryName="Exams" });
			}
			procCodeImportPlan.ListChanges.Add(new B.ProcCodeImportChange { CodeNum=31,ProcCode="Z0003",DescriptNew="Newer words" });
			ProcedureCodeImportDone procedureCodeImportDone=ProcedureCodesApi.ApplyImport(procCodeImportPlan);
			Assert.AreEqual(2,procedureCodeImportDone.Result.CountAdded);
			CollectionAssert.AreEquivalent(new[] { "BAD01: This code cannot be used.","BAD02: This code cannot be used." },procedureCodeImportDone.ListRefused);
			JsonObject body=_kit.GetBody();
			CollectionAssert.AreEqual(new[] { "Z0001","Z0002" },body["Adds"]!.AsArray().Select(x => (string?)x!["Code"]!["ProcCode"]).ToArray());
			Assert.AreEqual("Exams",(string?)body["Adds"]![0]!["CategoryName"]);
			AssertJson("[{'CodeNum':31,'Descript':'Newer words'}]",body["Changes"]);
			Assert.AreEqual("Cdt",(string?)body["Source"]);
			_kit.AssertRequests("POST /procedurecodes/ApplyImport","POST /procedurecodes/ApplyImport");
			//Procedure Code Tools' own list, and one the program exported.
			ProcedureCodesApi.ApplyImport(new List<B.ProcedureCode> { new B.ProcedureCode { ProcCode="N0001",Descript="Example",ProcTime="/X/",ProcCatDescript="Never Used" } },isNCodes:true);
			body=_kit.GetBody();
			Assert.AreEqual("NCodes Never Used",(string?)body["Source"]+" "+(string?)body["Adds"]![0]!["CategoryName"]);
			ProcedureCodesApi.ApplyImport(new List<B.ProcedureCode> { new B.ProcedureCode { ProcCode="Z0009",Descript="Example",ProcTime="/X/" } });
			Assert.AreEqual("Xml",(string?)_kit.GetBody()["Source"]);
			//A refusal that names no row is the whole import's.
			_kit.Api.RefusalNext=Refused(403,"forbidden","Not authorized.");
			Assert.ThrowsExactly<ApiForbiddenException>(() => ProcedureCodesApi.ApplyImport(procCodeImportPlan));
		}
		#endregion Procedure codes
	}
}
