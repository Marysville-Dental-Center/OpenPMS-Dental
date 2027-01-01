// CODES-SEVERAL (docs/specs/choose-several-codes.md): several codes chosen in the Procedure Codes list, kept over another search, in their order; and the button beside the codes of an auto note.
// On this run's scratch database, made-up codes only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace ODOPTSTests {
	[TestClass]
	public partial class SeveralCodesTests {
		private readonly List<ProcedureCode> _listCodes=new List<ProcedureCode>();

		[TestInitialize]
		public void TestInitialize() {
			ScratchDb.Begin();
			Security.CurUser=AccessRig.NewUser("Synthetic-9",null,AccessRig.NewGroup(EnumPermType.SecurityAdmin,EnumPermType.Setup,EnumPermType.FeeSchedEdit,EnumPermType.AutoNoteQuickNoteEdit));
			FeeSchedT.GetNewFeeSched(FeeScheduleType.Normal,AccessRig.NewName(" "));
			FeeScheds.RefreshCache();
			Def def=DefT.CreateDefinition(DefCat.ProcCodeCats,AccessRig.NewName("Codes "));
			foreach(string letter in new[] { "A","B","C","D" }) {//in the list in this order
				_listCodes.Add(ProcedureCodeT.CreateProcCode(AccessRig.NewName("T"+letter),abbrDesc:"Sample",procCat:def.DefNum,descript:"Sample code"));
			}
		}

		private string A => _listCodes[0].ProcCode;
		private string B => _listCodes[1].ProcCode;
		private string C => _listCodes[2].ProcCode;
		private string D => _listCodes[3].ProcCode;

		#region The list
		private static FormProcCodes Open(bool isSeveral=true) {
			FormProcCodes formProcCodes=new FormProcCodes { IsSelectionMode=true,CanAllowMultipleSelections=isSeveral };
			formProcCodes.CreateControl();
			AccessRig.Call(formProcCodes,"FormProcCodes_Load");
			return formProcCodes;
		}

		private static void Search(FormProcCodes formProcCodes,string text) {
			AccessRig.Get<TextBox>(formProcCodes,"textCode").Text=text;
			AccessRig.Call(formProcCodes,"FillGrid");
		}

		///<summary>As a click on the row: alone, or with Ctrl. The grid selects the rows when the button of the mouse goes down; then come its CellClick and MouseUp. No key can be held here, so with Ctrl the first
		///of the two, which looks for one, is left out.</summary>
		private static void Click(FormProcCodes formProcCodes,string procCode,bool isCtrl=false) {
			GridOD grid=AccessRig.Get<GridOD>(formProcCodes,"gridMain");
			int row=GetRow(grid,procCode);
			bool isSelected=grid.SelectedIndices.Contains(row);
			if(!isCtrl) {
				grid.SetAll(false);
			}
			grid.SetSelected(row,!isCtrl || !isSelected);
			if(!isCtrl) {
				AccessRig.Get<ODGridClickEventHandler>(grid,"CellClick")(grid,new ODGridClickEventArgs(1,row,MouseButtons.Left));
			}
			AccessRig.Call(grid,"OnMouseUp",new MouseEventArgs(MouseButtons.Left,1,20,60,0));
		}

		private static int GetRow(GridOD grid,string procCode) {
			int row=grid.ListGridRows.ToList().FindIndex(x => ((ProcedureCode)x.Tag).ProcCode==procCode);
			Assert.IsTrue(row>=0,procCode+" is not listed.");
			return row;
		}

		private static string GetLine(FormProcCodes formProcCodes) {
			return AccessRig.Get<Label>(formProcCodes,"_labelChosen").Text.Split('\n').Last();
		}

		private static string GetSelected(FormProcCodes formProcCodes) {
			return string.Join(",",AccessRig.Get<GridOD>(formProcCodes,"gridMain").SelectedTags<ProcedureCode>().Select(x => x.ProcCode));
		}

		private static string GetTaken(FormProcCodes formProcCodes) {
			return string.Join(",",formProcCodes.ListProcedureCodesSelected.Select(x => x.ProcCode));
		}

		///<summary>For a test of another window: chooses the codes in the list that opened over it, in this order, each under a search of its own.</summary>
		private static void Choose(Form form,params string[] arrayProcCodes) {
			FormProcCodes formProcCodes=(FormProcCodes)form;
			Assert.IsTrue(formProcCodes.CanAllowMultipleSelections);
			foreach(string procCode in arrayProcCodes) {
				Search(formProcCodes,procCode);
				Click(formProcCodes,procCode,isCtrl:true);
			}
			AccessRig.Call(formProcCodes,"butOK_Click");
		}

		[TestMethod]
		public void WhatWasChosen_StaysOverAnotherSearch_InTheOrderOfChoosing() {
			AccessRig.Run(() => {
				using FormProcCodes formProcCodes=Open();
				Assert.AreEqual("",GetLine(formProcCodes));
				Click(formProcCodes,C);
				Search(formProcCodes,A);
				Assert.AreEqual("",GetSelected(formProcCodes),"Not in the list now.");
				Assert.AreEqual("Chosen (1): "+C,GetLine(formProcCodes));
				Click(formProcCodes,A,isCtrl:true);
				Assert.AreEqual("Chosen (2): "+C+", "+A,GetLine(formProcCodes));
				Search(formProcCodes,"");
				Assert.AreEqual(A+","+C,GetSelected(formProcCodes),"Both are selected again.");
				OpenPmsDental.UI.ListBox listCategories=AccessRig.Get<OpenPmsDental.UI.ListBox>(formProcCodes,"listCategories");
				listCategories.ClearSelected();
				AccessRig.Call(formProcCodes,"FillGrid");
				Assert.AreEqual(0,AccessRig.Get<GridOD>(formProcCodes,"gridMain").ListGridRows.Count);
				AccessRig.Call(formProcCodes,"butAll_Click");
				Click(formProcCodes,B,isCtrl:true);
				Click(formProcCodes,C,isCtrl:true);
				Assert.AreEqual("Chosen (2): "+A+", "+B,GetLine(formProcCodes));
				AccessRig.Call(formProcCodes,"butOK_Click");
				Assert.AreEqual(DialogResult.OK,formProcCodes.DialogResult);
				Assert.AreEqual(A+","+B,GetTaken(formProcCodes));
				Assert.AreEqual(_listCodes[0].CodeNum,formProcCodes.CodeNumSelected);
			});
		}

		///<summary>A wrong code clicked, then another search and the right one: the right one alone goes in. Both would be charged.</summary>
		[TestMethod]
		public void AClickAlone_TakesOnlyThatOne_AlsoAfterAnotherSearch() {
			AccessRig.Run(() => {
				using FormProcCodes formProcCodes=Open();
				Click(formProcCodes,A);
				Click(formProcCodes,B,isCtrl:true);
				Click(formProcCodes,D);
				Assert.AreEqual("Chosen (1): "+D,GetLine(formProcCodes));
				Search(formProcCodes,C);
				Click(formProcCodes,C);
				Assert.AreEqual("Chosen (1): "+C,GetLine(formProcCodes));
				AccessRig.Call(formProcCodes,"butOK_Click");
				Assert.AreEqual(C,GetTaken(formProcCodes));
			});
		}

		[TestMethod]
		public void Clear_TakesAllAway_AlsoWhatTheListDoesNotShow() {
			List<string> listMessages=AccessRig.Run(() => {
				using FormProcCodes formProcCodes=Open();
				Click(formProcCodes,C);
				Search(formProcCodes,A);
				Click(formProcCodes,A,isCtrl:true);
				AccessRig.Call(formProcCodes,"butClearChosen_Click");
				Assert.AreEqual("",GetLine(formProcCodes)+GetSelected(formProcCodes));
				Search(formProcCodes,"");
				Assert.AreEqual("",GetSelected(formProcCodes));
				AccessRig.Call(formProcCodes,"butOK_Click");
				Assert.AreNotEqual(DialogResult.OK,formProcCodes.DialogResult);
			});
			StringAssert.Contains(listMessages.Single(),"Please select a procedure code first.");
		}

		[TestMethod]
		public void ADoubleClick_TakesThatOneAtOnce_AndNothingElse() {
			AccessRig.Run(() => {
				foreach(bool isAlone in new[] { true,false }) {
					using FormProcCodes formProcCodes=Open();
					if(!isAlone) {
						Click(formProcCodes,D);
						Search(formProcCodes,B);
					}
					AccessRig.Call(formProcCodes,"gridMain_CellDoubleClick",null,new ODGridClickEventArgs(1,GetRow(AccessRig.Get<GridOD>(formProcCodes,"gridMain"),B),MouseButtons.Left));
					Assert.AreEqual(DialogResult.OK,formProcCodes.DialogResult);
					Assert.AreEqual(B,GetTaken(formProcCodes));
				}
			});
		}

		///<summary>A window for one code is as it was.</summary>
		[TestMethod]
		public void WhereOneCodeIsTaken_NothingChanged() {
			AccessRig.Run(() => {
				using FormProcCodes formProcCodes=Open(isSeveral:false);
				GridOD grid=AccessRig.Get<GridOD>(formProcCodes,"gridMain");
				Assert.AreEqual(GridSelectionMode.OneCell,grid.SelectionMode);
				Assert.IsFalse(formProcCodes.Controls.Find("labelChosen",true).Any());
				AccessRig.Call(formProcCodes,"gridMain_CellDoubleClick",null,new ODGridClickEventArgs(1,GetRow(grid,B),MouseButtons.Left));
				Assert.AreEqual(B,GetTaken(formProcCodes));
				Assert.AreEqual(_listCodes[1].CodeNum,formProcCodes.CodeNumSelected);
			});
		}
		#endregion The list

		#region Auto Note
		[TestMethod]
		public void AddCodes_TakesNoneTwice_AndKeepsWhatWasTyped() {
			Assert.AreEqual("D2330-D2394,D2950,D1110",AutoNoteProcCodes.AddCodes("D2330-D2394, D2950",new[] { "D2391","d2950","D1110","D1110" },out _));
			Assert.AreEqual("D0120,D0274",AutoNoteProcCodes.AddCodes("",new[] { "D0120","D0274" },out _));
			Assert.AreEqual("D2330-D2394",AutoNoteProcCodes.AddCodes("D2330-D2394",new string[0],out _));
			Assert.IsNull(AutoNoteProcCodes.AddCodes("D2394-D2330",new[] { "D1110" },out string error));
			StringAssert.Contains(error,"D2394-D2330");
		}

		[TestMethod]
		public void AutoNoteEdit_TheButtonAddsTheChosenCodes_AndIsNotThereWithoutThePermission() {
			AccessRig.Run(() => {
				using FormAutoNoteEdit formAutoNoteEdit=new FormAutoNoteEdit { IsNew=true,AutoNoteCur=new AutoNote { AutoNoteName="Sample",MainText="" } };
				formAutoNoteEdit.Show();
				Assert.IsTrue(AccessRig.Get<Control>(formAutoNoteEdit,"butProcCodes").Visible);
				Control textProcCodes=AccessRig.Get<Control>(formAutoNoteEdit,"textProcCodes");
				textProcCodes.Text="D2330-D2394, "+B;
				AccessRig.Call(formAutoNoteEdit,"butProcCodes_Click");
				Assert.AreEqual("D2330-D2394,"+B+","+C+","+A,textProcCodes.Text);
				formAutoNoteEdit.Close();
				Security.CurUser=AccessRig.NewUser("Synthetic-9",null,AccessRig.NewGroup(EnumPermType.Setup));
				using FormAutoNoteEdit formAutoNoteEditRead=new FormAutoNoteEdit { IsNew=true,AutoNoteCur=new AutoNote { AutoNoteName="Sample",MainText="" } };
				formAutoNoteEditRead.Show();
				Assert.IsFalse(AccessRig.Get<Control>(formAutoNoteEditRead,"butProcCodes").Visible);
			},actionWindow:form => Choose(form,C,B,A));
		}
		#endregion Auto Note
	}
}
