// MA-ROUTE-PROC (docs/specs/api-procedures.md, section 7.1): Edit Procedure tidies some values of old or converted data by itself (a surface of a code that takes none). For a procedure on a claim the
// API locks them, so what nobody changed is saved as it is stored, and a note can be. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using BPROCTests;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Procs;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	public partial class ProcedureWindowTests {
		private static readonly string[] _arrayColumnsLocked=new[] { "CodeNum","ToothNum","ToothRange","Surf" };

		///<summary>Opens the procedure on the sent claim with these stored values, does something in its window and saves it. The service refuses what it locks. What was sent of the procedure's row, "" for
		///nothing; isClosed: the save went through.</summary>
		private static (string Sent,string Messages,bool IsClosed) SaveClaimed(Action<JsonObject> actionStored,Action<FormProcEdit> action) {
			return SaveProc(_procNumClaimed,actionStored,action);
		}

		private static (string Sent,string Messages,bool IsClosed) SaveProc(long procNum,Action<JsonObject> actionStored,Action<FormProcEdit> action,string method="butSave_Click",
			bool isPreauth=false,Action<JsonObject>? actionAnswer=null,Action<B.Procedure>? actionAfter=null)
		{
			string sent="no save";
			bool isClosed=false;
			List<string> listMessages=WindowRig.Run(() => {
				using Rig rig=new Rig(isApi:true);
				actionStored(rig.Practice!.GetEdit(procNum)["Procedure"]!.AsObject());
				if(procNum!=_procNumClaimed) {
					rig.Practice.GetEdit(procNum)["ClaimProcs"]=new JsonArray();//the planned one of the practice is on a preauthorization
				}
				if(isPreauth) {
					JsonObject jsonObjectClaimed=rig.Practice.GetEdit(_procNumClaimed);
					JsonObject jsonObjectClaimProc=jsonObjectClaimed["ClaimProcs"]!.AsArray().First(x => (long)x!["ClaimNum"]!>0)!.DeepClone().AsObject();
					jsonObjectClaimProc["ProcNum"]=procNum;
					jsonObjectClaimProc["Status"]="Preauth";
					rig.Practice.GetEdit(procNum)["ClaimProcs"]!.AsArray().Add(jsonObjectClaimProc);
					rig.Practice.GetEdit(procNum)["Claims"]=jsonObjectClaimed["Claims"]!.DeepClone();
				}
				JsonObject jsonObjectStored=rig.Practice.GetEdit(procNum)["Procedure"]!.DeepClone().AsObject();
				jsonObjectStored.Remove("ETag");
				string path=ProceduresApiKit.PathOf(procNum);
				rig.Kit!.Lists.Documents[path]=jsonObjectStored;
				rig.Kit.Lists.Serve(ApiOperations.SaveProcedure,call => {
					JsonObject jsonObjectSent=call.Body["Procedure"] as JsonObject??new JsonObject();
					sent=string.Join(",",jsonObjectSent.Select(x => x.Key+"="+x.Value).OrderBy(x => x,StringComparer.Ordinal));
					if((isPreauth || procNum==_procNumClaimed) && jsonObjectSent.Any(x => _arrayColumnsLocked.Contains(x.Key))) {
						throw ProceduresApiKit.Refused(409,"on_claim","The code, tooth and surfaces of a procedure attached to a claim cannot be changed.");
					}
					JsonObject jsonObject=rig.Kit.Lists.Documents[path].DeepClone().AsObject();
					foreach(KeyValuePair<string,JsonNode?> keyValuePair in jsonObjectSent) {
						jsonObject[keyValuePair.Key]=keyValuePair.Value?.DeepClone();
					}
					actionAnswer?.Invoke(jsonObject);
					rig.Kit.Lists.Documents[path]=jsonObject;
					return jsonObject.DeepClone();
				},call => path);
				ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Procedures;
				using FormProcEdit formProcEdit=rig.OpenEdit(procNum);
				action(formProcEdit);
				WindowRig.Call(formProcEdit,method);
				isClosed=formProcEdit.DialogResult==DialogResult.OK;
				actionAfter?.Invoke(Get<B.Procedure>(formProcEdit,"_procedure"));
			});
			return (sent,string.Join(" | ",listMessages),isClosed);
		}

		private static void AssertOnlyTheNote(string procCode,string toothNum,string surf,string toothRange="",Action<JsonObject>? actionStored=null,bool isMiscOff=false) {
			(string sent,string messages,bool isClosed)=SaveClaimed(x => {
				x["CodeNum"]=B.ProcedureCodes.GetCodeNum(procCode);
				x["ToothNum"]=toothNum;
				x["Surf"]=surf;
				x["ToothRange"]=toothRange;
				actionStored?.Invoke(x);
			},x => {
				Get<Control>(x,"textClaimNote").Text="Sample claim note.";
				Get<Control>(x,"textUnitQty").Enabled&=!isMiscOff;//as for a user without the permission
			});
			Assert.AreEqual("ClaimNote=Sample claim note.",sent,messages);
			Assert.IsTrue(isClosed,messages);
		}

		[TestMethod]
		[Timeout(180000)]
		public void OnAClaim_ACrownWithASurface_ItsNoteIsSaved() {
			AssertOnlyTheNote("D7140","3","MO");
		}

		[TestMethod]
		[Timeout(180000)]
		public void OnAClaim_AFillingWithAQuadrant_ItsNoteIsSaved() {
			AssertOnlyTheNote("D2391","","UR");
			AssertOnlyTheNote("D2391","3","UR");
		}

		[TestMethod]
		[Timeout(180000)]
		public void OnAClaim_AToothAtACodeWithoutOne_ItsNoteIsSaved() {
			AssertOnlyTheNote("D0120","3","MO","1,2");
		}

		[TestMethod]
		[Timeout(180000)]
		public void OnAClaim_WhatElseTheWindowTidies_StaysAsItIsStored() {
			AssertOnlyTheNote("D2391","3","MO",actionStored:x => {
				x["ProcFee"]=80.125;
				x["UnitQty"]=0;
				x["IcdVersion"]=0;
				x["DiagnosticCode2"]="K02.9";
				x["Prosthesis"]="I";
				x["MedicalCode"]="OLD1";
			},isMiscOff:true);
		}

		[TestMethod]
		[Timeout(180000)]
		public void CompletedWork_WhoseBoxesAreOn_IsAskedAsBefore_AndNotWhenTheyAreOff() {
			(string Sent,string Messages,bool IsClosed) Save(bool isOff) => SaveProc(_chartDb.ProcNumDone,x => { x["ToothNum"]="";x["Surf"]="UR"; },x => {
				Get<Control>(x,"textClaimNote").Text="Sample claim note.";
				Get<Control>(x,"textTooth").Enabled=!isOff;//as for a user without the permission
			});
			(string sent,string messages,bool isClosed)=Save(isOff:false);
			Assert.AreEqual("no save",sent);
			Assert.IsFalse(isClosed);
			StringAssert.Contains(messages,"Please fix tooth number or surfaces first.");
			(sent,messages,isClosed)=Save(isOff:true);
			Assert.AreEqual("ClaimNote=Sample claim note.",sent,messages);
			Assert.IsTrue(isClosed,messages);
		}

		[TestMethod]
		[Timeout(180000)]
		public void OnAClaim_ASurfaceThatSomebodyChanges_IsSent_AndRefused() {
			(string sent,string messages,bool isClosed)=SaveClaimed(x => {
				x["ToothNum"]="3";
				x["Surf"]="MO";
			},x => Get<Control>(x,"textSurfaces").Text="MOD");
			Assert.AreEqual("Surf=MOD",sent,messages);
			Assert.IsFalse(isClosed);
			StringAssert.Contains(messages,"attached to a claim cannot be changed");
		}

		[TestMethod]
		[Timeout(180000)]
		public void NotOnAClaim_WhatTheServiceTidies_IsTakenFromItsAnswer() {
			string surf="none";
			(string sent,string messages,bool isClosed)=SaveProc(_chartDb.ProcNumDone,x => { x["CodeNum"]=B.ProcedureCodes.GetCodeNum("D7140");x["Surf"]="MO"; },
				x => Get<Control>(x,"textClaimNote").Text="Sample claim note.",actionAnswer:x => x["Surf"]="",actionAfter:x => surf=x.Surf);
			Assert.AreEqual("ClaimNote=Sample claim note.",sent,messages);
			Assert.IsTrue(isClosed,messages);
			Assert.AreEqual("",surf);
		}

		private static void WithToothNumbers(B.ToothNumberingNomenclature toothNumberingNomenclature,Action action) {
			ScratchDb.Connect(_dbName);
			int toothNumbersWas=B.PrefC.GetInt(B.PrefName.UseInternationalToothNumbers);
			B.Prefs.UpdateInt(B.PrefName.UseInternationalToothNumbers,(int)toothNumberingNomenclature);
			try {
				action();
			}
			finally {
				ScratchDb.Connect(_dbName);
				B.Prefs.UpdateInt(B.PrefName.UseInternationalToothNumbers,toothNumbersWas);
			}
		}

		///<summary>With every numbering the window opens for a tooth that is none, which has no number to translate, and for one that has.</summary>
		[TestMethod]
		[Timeout(600000)]
		[DataRow(B.ToothNumberingNomenclature.Universal,"8")]
		[DataRow(B.ToothNumberingNomenclature.FDI,"11")]
		[DataRow(B.ToothNumberingNomenclature.Haderup,"1+")]
		[DataRow(B.ToothNumberingNomenclature.Palmer,"")]
		public void OnAClaim_WithEveryToothNumbering_ItsNoteIsSaved(B.ToothNumberingNomenclature toothNumberingNomenclature,string toothShown) {
			WithToothNumbers(toothNumberingNomenclature,() => {
				if(toothShown!="") {
					Assert.AreEqual(toothShown,B.Tooth.Display("8"));
				}
				AssertOnlyTheNote("D7140","","");
				AssertOnlyTheNote("D7140","0","");
				AssertOnlyTheNote("D2391","0","MO");
				AssertOnlyTheNote("D2391","","MO");
				AssertOnlyTheNote("D7140","8","MO");
				AssertOnlyTheNote("D2391","8","MF");
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void WhatCannotBeWorkedOut_LeavesTheWindowOpen_WithNothingKept() {
			WindowRig.Run(() => {
				using Rig rig=new Rig(isApi:true);
				ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Procedures;
				using FormProcEdit formProcEdit=rig.OpenEdit(_procNumClaimed);
				Assert.IsNotNull(typeof(FormProcEdit).GetField("_procedureUntouched",FLAGS)!.GetValue(formProcEdit));
				System.Reflection.FieldInfo fieldInfo=typeof(FormProcEdit).GetField("_patient",FLAGS)!;
				object? patient=fieldInfo.GetValue(formProcEdit);
				fieldInfo.SetValue(formProcEdit,null);
				WindowRig.CallThis(formProcEdit,"NoteUntouched");
				fieldInfo.SetValue(formProcEdit,patient);
				Assert.IsNull(typeof(FormProcEdit).GetField("_procedureUntouched",FLAGS)!.GetValue(formProcEdit));
			});
		}

		private static void SetCode(FormProcEdit formProcEdit,string procCode) {
			B.ProcedureCode procedureCode=B.ProcedureCodes.GetProcCode(procCode);
			Get<B.Procedure>(formProcEdit,"_procedure").CodeNum=procedureCode.CodeNum;
			typeof(FormProcEdit).GetField("_procedureCode",FLAGS)!.SetValue(formProcEdit,procedureCode);
		}

		[TestMethod]
		[Timeout(180000)]
		public void NotOnAClaim_WithAnotherCode_TheSurfaceGoesWithTheOldOne_AndTheWindowAsksAsBefore() {
			(string sent,string messages,bool isClosed)=SaveProc(_chartDb.ProcNumDone,x => { },x => SetCode(x,"D7140"));
			Assert.AreEqual("CodeNum="+B.ProcedureCodes.GetCodeNum("D7140")+",Surf=",sent,messages);
			Assert.IsTrue(isClosed,messages);
			(sent,messages,isClosed)=SaveProc(_chartDb.ProcNumDone,x => { x["ToothNum"]="";x["Surf"]="UR"; },x => SetCode(x,"D2150"));
			Assert.AreEqual("no save",sent);
			Assert.IsFalse(isClosed);
			StringAssert.Contains(messages,"Please fix tooth number or surfaces first.");
		}

		[TestMethod]
		[Timeout(180000)]
		public void APlannedOne_SetCompleteInTheWindow_IsTidiedAsBefore() {
			(string sent,string messages,bool isClosed)=SaveProc(_chartDb.ProcNumPlan,x => x["CodeNum"]=B.ProcedureCodes.GetCodeNum("D7140"),
				x => B.Prefs.UpdateBool(B.PrefName.AllowSettingProcsComplete,true),"butSetComplete_Click");//in this class's own database
			List<string> listSent=sent.Split(',').ToList();
			CollectionAssert.Contains(listSent,"ProcStatus=C",sent+" "+messages);
			CollectionAssert.Contains(listSent,"Surf=",sent);
			Assert.IsTrue(isClosed,messages);
		}

		///<summary>On a preauthorization the boxes of the tooth and the surfaces are off, also after Edit Anyway: the window doesn't ask for what nobody can enter there.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void APlannedOneOnAPreauthorization_SetComplete_KeepsWhatNobodyCanCorrect() {
			bool isReadOnly=false;
			(string sent,string messages,bool isClosed)=SaveProc(_chartDb.ProcNumPlan,x => { x["ToothNum"]="";x["Surf"]="UR"; },x => {
				B.Prefs.UpdateBool(B.PrefName.AllowSettingProcsComplete,true);
				WindowRig.Call(x,"butEditAnyway_Click");
				isReadOnly=Get<TextBox>(x,"textTooth").ReadOnly && Get<TextBox>(x,"textSurfaces").ReadOnly;
			},"butSetComplete_Click",isPreauth:true);
			Assert.IsTrue(isReadOnly,messages);
			List<string> listSent=sent.Split(',').ToList();
			CollectionAssert.Contains(listSent,"ProcStatus=C",sent+" "+messages);
			Assert.IsFalse(listSent.Any(x => _arrayColumnsLocked.Contains(x.Split('=')[0])),sent);
			Assert.IsTrue(isClosed,messages);
		}

		[TestMethod]
		[Timeout(180000)]
		public void ANewOne_MadeFromAnOldOne_IsTidiedAsBefore() {
			ProcedureSave? procedureSave=null;
			List<string> listMessages=WindowRig.Run(() => {
				using Rig rig=new Rig(isApi:true);
				B.Procedure procedure=B.Procedures.GetOneProc(_chartDb.ProcNumPlan,false);
				procedure.CodeNum=B.ProcedureCodes.GetCodeNum("D7140");
				ChartEntry.MakeUnsaved(procedure);
				B.Family family=B.Patients.GetFamily(_chartDb.Anna.PatNum);
				ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Procedures;
				using FormProcEdit formProcEdit=new FormProcEdit(procedure,family.GetPatient(_chartDb.Anna.PatNum),family) { IsNew=true,ActionCollect=(x,y) => procedureSave=x };
				formProcEdit.StartPosition=FormStartPosition.Manual;
				formProcEdit.Location=new System.Drawing.Point(-6000,0);
				formProcEdit.Show();
				Rig.Pump(100);
				WindowRig.Call(formProcEdit,"butSave_Click");
			});
			Assert.IsNotNull(procedureSave,string.Join(" | ",listMessages));
			Assert.AreEqual("3,",procedureSave.Procedure.ToothNum+","+procedureSave.Procedure.Surf);
		}

		[TestMethod]
		public void KeepStored_ValuesThatBelongTogether_StayTogether() {
			B.Procedure procedureOld=ProceduresApiKit.MakeProcedure(1,x => { x.DiagnosticCode2="K02.9";x.IcdVersion=0;x.UnitQty=0; });
			B.Procedure procedureUntouched=procedureOld.Copy();
			procedureUntouched.DiagnosticCode="K02.9";
			procedureUntouched.DiagnosticCode2="";
			procedureUntouched.IcdVersion=10;
			procedureUntouched.UnitQty=1;
			B.Procedure procedure=procedureUntouched.Copy();
			procedure.DiagnosticCode2="K03.1";
			ProcedureSaves.KeepStored(procedure,procedureOld,procedureUntouched);
			Assert.AreEqual("K02.9,K03.1,10,0",string.Join(",",procedure.DiagnosticCode,procedure.DiagnosticCode2,procedure.IcdVersion,procedure.UnitQty));
			//another code: what follows from it is meant
			procedureOld=ProceduresApiKit.MakeProcedure(1,x => x.Surf="MO");
			procedureUntouched=procedureOld.Copy();
			procedureUntouched.Surf="";
			procedure=procedureUntouched.Copy();
			procedure.CodeNum=99;
			ProcedureSaves.KeepStored(procedure,procedureOld,procedureUntouched);
			Assert.AreEqual("",procedure.Surf);
		}
	}
}
