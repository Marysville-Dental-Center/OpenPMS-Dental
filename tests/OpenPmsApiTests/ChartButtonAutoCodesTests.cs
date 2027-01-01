// A procedure button's auto codes: one click can make several procedures of them, and each is sent as it was made. The rig is that of ChartModuleTests.
// Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using BPROCTests;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using Crud=OpenPmsDentalBusiness.Crud;

namespace OpenPmsApi.Tests {
	public partial class ChartModuleTests {
		///<summary>A button with the same auto code countItems times. The auto code has these codes, which it makes if they are not there, each with its condition, null for none.</summary>
		private static ProcButton AddButtonWithAutoCode(int countItems,TreatmentArea treatmentArea,params (string procCode,AutoCondition? autoCondition)[] arrayCodes) {
			ProcButton procButton=AddListsForSeveralCodes();
			AutoCode autoCode=new AutoCode { Description="Sample auto code "+arrayCodes[0].procCode };
			autoCode.AutoCodeNum=Crud.AutoCodeCrud.Insert(autoCode);
			foreach((string procCode,AutoCondition? autoCondition) in arrayCodes) {
				ProcedureCode procedureCode=new ProcedureCode { ProcCode=procCode,Descript="sample "+procCode,AbbrDesc=procCode,TreatArea=treatmentArea,ProcCat=Defs.GetDefsForCategory(DefCat.ProcCodeCats,true)[0].DefNum };
				AutoCodeItem autoCodeItem=new AutoCodeItem { AutoCodeNum=autoCode.AutoCodeNum,CodeNum=Crud.ProcedureCodeCrud.Insert(procedureCode) };
				autoCodeItem.AutoCodeItemNum=Crud.AutoCodeItemCrud.Insert(autoCodeItem);
				if(autoCondition!=null) {
					Crud.AutoCodeCondCrud.Insert(new AutoCodeCond { AutoCodeItemNum=autoCodeItem.AutoCodeItemNum,Cond=autoCondition.Value });
				}
			}
			for(int i=0;i<countItems;i++) {
				Crud.ProcButtonItemCrud.Insert(new ProcButtonItem { ProcButtonNum=procButton.ProcButtonNum,AutoCodeNum=autoCode.AutoCodeNum,ItemOrder=i });
			}
			Cache.Refresh(InvalidType.AllLocal);
			return procButton;
		}

		///<summary>One click on the button with these teeth marked. Each procedure that was sent: code, area, range.</summary>
		private string ClickButton(Func<ProcButton> funcMakeButton,params string[] arrayTeeth) {
			return ClickButton(funcMakeButton,ProcStat.TP,out List<string> _,arrayTeeth);
		}

		private string ClickButton(Func<ProcButton> funcMakeButton,ProcStat procStat,out List<string> listMessages,params string[] arrayTeeth) {
			string entries="";
			listMessages=WindowRig.Run(() => {
				ScratchDb.Connect(_dbName);
				ProcButton procButton=funcMakeButton();
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.RouteSaves();
				moduleRig.Show(_chartDb.Anna);
				typeof(ControlChart).GetField("_procStatNew",FLAGS)!.SetValue(moduleRig.Module,procStat);
				List<JsonObject> listBodies=ServeCreate(moduleRig,_chartDb.Anna);
				SetTeeth(moduleRig,arrayTeeth);
				moduleRig.Call("ProcButtonClicked",procButton,null);
				moduleRig.WaitShown();
				entries=string.Join("; ",listBodies.Single()["Entries"]!.AsArray().Select(x => string.Join(" ",new[] {
					ProcedureCodes.GetStringProcCode((long)x!["CodeNum"]!),(string?)x["Surf"],(string?)x["ToothRange"] }.Where(y => !string.IsNullOrEmpty(y)))));
			},form => false);
			return entries;
		}

		///<summary>A button whose codes are on later visits than the practice has priorities for. A new priority is a definition, which the API takes only from somebody who may change definitions: whoever may not reads
		///it before anything is entered. Before, the click ended in an error.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AButtonWithVisits_ThatNeedsNewPriorities_SaysWhatIsMissing_AndEntersNothing() {
			int countCreates=-1;
			List<string> listMessages=WindowRig.Run(() => {
				ScratchDb.Connect(_dbName);
				ProcButton procButton=AddListsForSeveralCodes();
				long procButtonItemNum=Crud.ProcButtonItemCrud.Insert(new ProcButtonItem { ProcButtonNum=procButton.ProcButtonNum,CodeNum=GetCodeNum("D0120") });
				ProcButtonItemVisits.InsertMany(new List<ProcButtonItemVisit> { new ProcButtonItemVisit { ProcButtonItemNum=procButtonItemNum,Visit=ProcButtonVisits.VISIT_MAXIMUM } });
				Cache.Refresh(InvalidType.AllLocal);
				Assert.IsTrue(Defs.GetDefsForCategory(DefCat.TxPriorities,true).Count<ProcButtonVisits.VISIT_MAXIMUM);
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				Security.CurUser=new Userod { UserNum=987654,UserName="Charts only" };//in no group
				Assert.IsFalse(Security.IsAuthorized(EnumPermType.DefEdit,true));
				moduleRig.RouteSaves();
				moduleRig.Show(_chartDb.Anna);
				typeof(ControlChart).GetField("_procStatNew",FLAGS)!.SetValue(moduleRig.Module,ProcStat.TP);
				List<JsonObject> listBodies=ServeCreate(moduleRig,_chartDb.Anna);
				moduleRig.Call("ProcButtonClicked",procButton,null);
				moduleRig.WaitShown();
				countCreates=listBodies.Count;
			},form => false);
			Assert.AreEqual(0,countCreates);
			Assert.AreEqual(1,listMessages.Count(x => x.Contains("Nothing was entered.",StringComparison.Ordinal) && x.Contains(GroupPermissions.GetDesc(EnumPermType.DefEdit),StringComparison.Ordinal)),
				string.Join(" | ",listMessages));
		}

		///<summary>Without a tooth the quadrants go in one after the other, as with a button's plain codes. The fourth had none, and could not be entered.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void FourAutoCodesOfAQuadrant_WithoutATooth_AreTheFourQuadrants() {
			Assert.AreEqual("T4342 UR; T4342 UL; T4342 LL; T4342 LR",ClickButton(() => AddButtonWithAutoCode(4,TreatmentArea.Quad,("T4342",null))));
		}

		///<summary>An auto code with an upper and a lower denture, teeth of both arches marked. Both went in as the lower one.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AnAutoCodeOfAnArch_WithTeethOfBoth_IsTheUpperAndTheLower() {
			Assert.AreEqual("T5110 U; T5120 L",ClickButton(() => AddButtonWithAutoCode(1,TreatmentArea.Arch,("T5110",AutoCondition.Maxillary),("T5120",AutoCondition.Mandibular)),"3","30"));
		}

		///<summary>Completed ones: the automations of both codes run. Only the lower one's did.</summary>
		[DataTestMethod]
		[Timeout(180000)]
		[DataRow(TreatmentArea.Arch,"T5111","T5121")]
		[DataRow(TreatmentArea.ToothRange,"T5215","T5216")]
		public void AnAutoCode_WithTeethOfBothArches_Completed_RunsTheAutomationsOfBothCodes(TreatmentArea treatmentArea,string procCodeUpper,string procCodeLower) {
			ScratchDb.Connect(_dbName);
			bool isAllowedWas=PrefC.GetBool(PrefName.AllowSettingProcsComplete);
			List<long> listAutomationNums=new List<long>();
			List<string> listMessages;
			try {
				Prefs.UpdateBool(PrefName.AllowSettingProcsComplete,true);
				foreach(string procCode in new[] { procCodeUpper,procCodeLower }) {
					listAutomationNums.Add(Crud.AutomationCrud.Insert(new Automation { Description="Sample "+procCode,Autotrigger=EnumAutomationTrigger.ProcedureComplete,ProcCodes=procCode,
						AutoAction=AutomationAction.PopUp,MessageContent="Automation of "+procCode,PatStatus=PatientStatus.Patient }));
				}
				ClickButton(() => AddButtonWithAutoCode(1,treatmentArea,(procCodeUpper,AutoCondition.Maxillary),(procCodeLower,AutoCondition.Mandibular)),ProcStat.C,out listMessages,"3","30");
			}
			finally {
				ScratchDb.Connect(_dbName);
				listAutomationNums.ForEach(x => DataCore.NonQ("DELETE FROM automation WHERE AutomationNum="+x));
				Prefs.UpdateBool(PrefName.AllowSettingProcsComplete,isAllowedWas);
				Cache.Refresh(InvalidType.AllLocal);
			}
			foreach(string procCode in new[] { procCodeUpper,procCodeLower }) {
				Assert.AreEqual(1,listMessages.Count(x => x.Contains("Automation of "+procCode,StringComparison.Ordinal)),string.Join(" | ",listMessages));
			}
		}

		///<summary>The same with partial dentures, each with its own teeth.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AnAutoCodeOfARange_WithTeethOfBothArches_IsTheUpperAndTheLower() {
			Assert.AreEqual("T5213 3,14; T5214 19,30",
				ClickButton(() => AddButtonWithAutoCode(1,TreatmentArea.ToothRange,("T5213",AutoCondition.Maxillary),("T5214",AutoCondition.Mandibular)),"3","14","19","30"));
		}
	}
}
