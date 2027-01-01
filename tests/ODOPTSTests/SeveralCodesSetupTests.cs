// CODES-SEVERAL (docs/specs/choose-several-codes.md, section 4): the setup windows that add codes to a list take several at once, in the order they were chosen, behind those that are there.
// Made-up codes only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;

namespace ODOPTSTests {
	public partial class SeveralCodesTests {
		private string GetCode(long codeNum) => _listCodes.Single(x => x.CodeNum==codeNum).ProcCode;

		[TestMethod]
		public void ProcedureButton_TakesSeveral_AndMarksThemForTheirVisit() {
			AccessRig.Run(() => {
				using FormProcButtonEdit formProcButtonEdit=new FormProcButtonEdit(new ProcButton { Description="Sample" }) { IsNew=true };
				AccessRig.Get<List<ProcButtonCodeVisit>>(formProcButtonEdit,"_listCodeVisits").Add(new ProcButtonCodeVisit { CodeNum=_listCodes[3].CodeNum });
				AccessRig.Call(formProcButtonEdit,"FillGridCodes",new object[] { new int[0] });
				AccessRig.Call(formProcButtonEdit,"butAdd_Click");
				Assert.AreEqual(D+","+C+","+A,string.Join(",",AccessRig.Get<List<ProcButtonCodeVisit>>(formProcButtonEdit,"_listCodeVisits").Select(x => GetCode(x.CodeNum))));
				CollectionAssert.AreEqual(new[] { 1,2 },AccessRig.Get<GridOD>(formProcButtonEdit,"gridCodes").SelectedIndices);
			},actionWindow:form => Choose(form,C,A));
		}

		[TestMethod]
		public void RecallType_TakesSeveral_AsTriggersAndAsProcedures() {
			AccessRig.Run(() => {
				using FormRecallTypeEdit formRecallTypeEdit=new FormRecallTypeEdit { RecallTypeCur=new RecallType { Description="Sample recall",TimePattern="",Procedures=D } };
				AccessRig.Call(formRecallTypeEdit,"FormRecallTypeEdit_Load");
				AccessRig.Call(formRecallTypeEdit,"butAddTrigger_Click");
				Assert.AreEqual(C+","+A,string.Join(",",AccessRig.Get<List<RecallTrigger>>(formRecallTypeEdit,"_listRecallTriggers").Select(x => GetCode(x.CodeNum))));
				AccessRig.Call(formRecallTypeEdit,"butAddProc_Click");
				Assert.AreEqual(D+","+C+","+A,formRecallTypeEdit.RecallTypeCur.Procedures);
			},actionWindow:form => Choose(form,C,A));
		}

		///<summary>What does not fit the column is said at once, and nothing of it is added.</summary>
		[TestMethod]
		public void RecallType_WhatDoesNotFit_IsSaid() {
			string procedures=string.Join(",",Enumerable.Repeat(A,300/(A.Length+1))).Substring(0,250);
			List<string> listMessages=AccessRig.Run(() => {
				using FormRecallTypeEdit formRecallTypeEdit=new FormRecallTypeEdit { RecallTypeCur=new RecallType { Description="Sample recall",TimePattern="",Procedures=procedures } };
				AccessRig.Call(formRecallTypeEdit,"butAddProc_Click");
				Assert.AreEqual(procedures,formRecallTypeEdit.RecallTypeCur.Procedures);
			},actionWindow:form => Choose(form,C,B));
			Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
		}

		[TestMethod]
		public void Automation_TakesSeveral() {
			AccessRig.Run(() => {
				using FormAutomationEdit formAutomationEdit=new FormAutomationEdit(new Automation { Description="Sample",ProcCodes="" });
				Control textProcCodes=AccessRig.Get<Control>(formAutomationEdit,"textProcCodes");
				textProcCodes.Text=D;
				AccessRig.Call(formAutomationEdit,"butProcCode_Click");
				Assert.AreEqual(D+","+C+","+A,textProcCodes.Text);
			},actionWindow:form => Choose(form,C,A));
		}

		[TestMethod]
		public void DefaultCardProcedures_TakeSeveral_NoneTwice() {
			AccessRig.Run(() => {
				using FormDefaultCCProcs formDefaultCCProcs=new FormDefaultCCProcs();
				AccessRig.Call(formDefaultCCProcs,"FormDefaultCCProcs_Load");
				List<string> listProcCodes=AccessRig.Get<List<string>>(formDefaultCCProcs,"_listStrCCProcs");
				listProcCodes.Clear();
				listProcCodes.Add(C);
				AccessRig.Call(formDefaultCCProcs,"butAddProc_Click");
				Assert.AreEqual(A+","+C,string.Join(",",AccessRig.Get<List<string>>(formDefaultCCProcs,"_listStrCCProcs")));
			},actionWindow:form => Choose(form,C,A));
		}

		[TestMethod]
		public void OrthoPlacement_TakesSeveral() {
			AccessRig.Run(() => {
				using UserControlOrtho userControlOrtho=new UserControlOrtho();
				List<long> listCodeNums=AccessRig.Get<List<long>>(userControlOrtho,"_listOrthoPlacementCodeNums");
				listCodeNums.Add(_listCodes[3].CodeNum);
				AccessRig.Call(userControlOrtho,"butPlacementProcsEdit_Click");
				Assert.AreEqual(D+","+C+","+A,string.Join(",",listCodeNums.Select(GetCode)));
			},actionWindow:form => Choose(form,C,A));
		}
	}
}
