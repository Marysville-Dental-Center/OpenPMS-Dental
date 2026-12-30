// The windows of fees on this run's scratch database: what Procedure Codes shows after Edit Fee Schedules, what clearing a fee takes away, and Delete in Edit Fee Schedule Group. Made-up fees only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using UnitTestsCore;

namespace ODOPTSTests {
	[TestClass]
	public class FeeWindowTests {
		private ProcedureCode _procedureCode=null!;

		[TestInitialize]
		public void TestInitialize() {
			ScratchDb.Begin();
			Security.CurUser=AccessRig.NewUser("Synthetic-9",null,AccessRig.NewGroup(EnumPermType.SecurityAdmin,EnumPermType.Setup,EnumPermType.FeeSchedEdit,EnumPermType.ProviderFeeEdit));
			Def def=DefT.CreateDefinition(DefCat.ProcCodeCats,AccessRig.NewName("Codes "));
			_procedureCode=ProcedureCodeT.CreateProcCode(AccessRig.NewName("T"),abbrDesc:"Sample",procCat:def.DefNum,descript:"Sample code");
		}

		private static FeeSched NewFeeSched(bool isGlobal,int itemOrder) {
			FeeSched feeSched=FeeSchedT.GetNewFeeSched(FeeScheduleType.Normal,AccessRig.NewName(" "),isGlobal);
			DataCore.NonQ("UPDATE feesched SET ItemOrder=ItemOrder+10");
			DataCore.NonQ("UPDATE feesched SET ItemOrder="+POut.Int(itemOrder)+" WHERE FeeSchedNum="+POut.Long(feeSched.FeeSchedNum));
			FeeScheds.RefreshCache();
			return FeeScheds.GetFirst(x => x.FeeSchedNum==feeSched.FeeSchedNum);
		}

		private static void Fill(FormProcCodes formProcCodes,FeeSched feeSched) {
			AccessRig.Get<OpenPmsDental.UI.ComboBox>(formProcCodes,"comboFeeSched1").SetSelectedKey<FeeSched>(feeSched.FeeSchedNum,x => x.FeeSchedNum);
			AccessRig.Call(formProcCodes,"SynchAndFillListFees",false);
			AccessRig.Call(formProcCodes,"FillGrid");
		}

		private int GetRow(GridOD grid) {
			int row=grid.ListGridRows.ToList().FindIndex(x => x.Tag is ProcedureCode procedureCode && procedureCode.CodeNum==_procedureCode.CodeNum);
			Assert.IsTrue(row>=0,"The code is not listed.");
			return row;
		}

		///<summary>The next schedule was in the box without its fees, and a fee typed there was a second one beside the one that was there.</summary>
		[TestMethod]
		public void ProcedureCodes_AfterTheScheduleShownIsHidden_ShowsTheFeesOfTheNextOne() {
			FeeSched feeSchedShown=NewFeeSched(isGlobal:true,1);
			FeeSched feeSchedNext=NewFeeSched(isGlobal:true,0);//the first of the list
			FeeT.CreateFee(feeSchedShown.FeeSchedNum,_procedureCode.CodeNum,50);
			FeeT.CreateFee(feeSchedNext.FeeSchedNum,_procedureCode.CodeNum,70);
			bool isOpened=false;
			AccessRig.Run(() => {
				using FormProcCodes formProcCodes=new FormProcCodes();
				formProcCodes.CreateControl();
				AccessRig.Call(formProcCodes,"FormProcCodes_Load");
				Fill(formProcCodes,feeSchedShown);
				GridOD grid=AccessRig.Get<GridOD>(formProcCodes,"gridMain");
				Assert.AreEqual("50.00",grid.ListGridRows[GetRow(grid)].Cells[4].Text);
				AccessRig.Call(formProcCodes,"butEditFeeSched_Click");
				Assert.IsTrue(isOpened);
				Assert.AreEqual(feeSchedNext.FeeSchedNum,AccessRig.Get<OpenPmsDental.UI.ComboBox>(formProcCodes,"comboFeeSched1").GetSelected<FeeSched>().FeeSchedNum);
				Assert.AreEqual("70.00",grid.ListGridRows[GetRow(grid)].Cells[4].Text);
			},actionWindow:form => {
				if(!(form is FormFeeScheds)) {
					return;
				}
				isOpened=true;
				DataCore.NonQ("UPDATE feesched SET IsHidden=1 WHERE FeeSchedNum="+POut.Long(feeSchedShown.FeeSchedNum));
				FeeScheds.RefreshCache();
			});
		}

		///<summary>Another schedule is chosen while the OpenPMS API gives no answer: the fees before stood under the new name, and one typed there went to the wrong schedule.</summary>
		[TestMethod]
		public void ProcedureCodes_WhenTheFeesOfAnotherScheduleCantBeRead_ShowsNone_AndTakesNoTyping() {
			FeeSched feeSchedBefore=NewFeeSched(isGlobal:true,1);
			FeeSched feeSchedChosen=NewFeeSched(isGlobal:true,0);
			FeeT.CreateFee(feeSchedBefore.FeeSchedNum,_procedureCode.CodeNum,50);
			FeeT.CreateFee(feeSchedChosen.FeeSchedNum,_procedureCode.CodeNum,70);
			bool isAway=false;
			ApiRouting.FuncIsReadRoutedOverride=apiArea => apiArea==ApiArea.InsuranceSetup && isAway
				? throw new ApiException("listFees",0,"","","The OpenPMS API is not answering.") : false;
			try {
				List<string> listMessages=AccessRig.Run(() => {
					using FormProcCodes formProcCodes=new FormProcCodes();
					formProcCodes.CreateControl();
					AccessRig.Call(formProcCodes,"FormProcCodes_Load");
					Fill(formProcCodes,feeSchedBefore);
					GridOD grid=AccessRig.Get<GridOD>(formProcCodes,"gridMain");
					Assert.AreEqual("50.00",grid.ListGridRows[GetRow(grid)].Cells[4].Text);
					Assert.IsTrue(grid.Columns[4].IsEditable);
					isAway=true;
					AccessRig.Get<OpenPmsDental.UI.ComboBox>(formProcCodes,"comboFeeSched1").SetSelectedKey<FeeSched>(feeSchedChosen.FeeSchedNum,x => x.FeeSchedNum);
					AccessRig.Call(formProcCodes,"comboFeeSched_SelectionChangeCommitted");
					int row=GetRow(grid);
					Assert.AreEqual("",grid.ListGridRows[row].Cells[4].Text,"Not the fee of the schedule before.");
					Assert.IsFalse(grid.Columns[4].IsEditable);
					StringAssert.Contains(grid.Title,"the fees could not be read");
					grid.ListGridRows[row].Cells[4].Text="55";
					AccessRig.Call(formProcCodes,"gridMain_CellLeave",null,new ODGridClickEventArgs(4,row,MouseButtons.Left));
					Assert.IsFalse(AccessRig.Get<bool>(formProcCodes,"_needsSynch"),"Nothing to save.");
					isAway=false;
					AccessRig.Call(formProcCodes,"gridMain_CellDoubleClick",null,new ODGridClickEventArgs(4,row,MouseButtons.Left));
					Assert.AreEqual("70.00",grid.ListGridRows[GetRow(grid)].Cells[4].Text);
					Assert.IsTrue(grid.Columns[4].IsEditable);
				});
				Assert.AreEqual(1,listMessages.Count,string.Join("|",listMessages));
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
			}
			Assert.AreEqual("50 70",DataCore.GetScalar("SELECT GROUP_CONCAT(ROUND(Amount) ORDER BY Amount SEPARATOR ' ') FROM fee WHERE CodeNum="+POut.Long(_procedureCode.CodeNum)));
		}

		///<summary>With "Fees as of" another day, a cleared fee that began earlier was gone for the days before too.</summary>
		[TestMethod]
		public void ProcedureCodes_AFeeClearedAsOfALaterDay_EndsOnThatDay() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.EasyNoClinics,"1"));
			DateTime dateBegun=DateTime.Today.AddDays(-60);
			DateTime dateAsOf=DateTime.Today.AddDays(30);
			foreach(bool isGlobal in new[] { true,false }) {
				FeeSched feeSched=NewFeeSched(isGlobal,0);
				Fees.Insert(new Fee { FeeSched=feeSched.FeeSchedNum,CodeNum=_procedureCode.CodeNum,Amount=90,DateEffective=dateBegun });
				AccessRig.Run(() => {
					using FormProcCodes formProcCodes=new FormProcCodes();
					formProcCodes.CreateControl();
					AccessRig.Call(formProcCodes,"FormProcCodes_Load");
					Fill(formProcCodes,feeSched);
					AccessRig.Get<Control>(formProcCodes,"textFeesAsOf").Text=dateAsOf.ToShortDateString();
					AccessRig.Call(formProcCodes,"ApplyFeesAsOf");
					GridOD grid=AccessRig.Get<GridOD>(formProcCodes,"gridMain");
					int row=GetRow(grid);
					Assert.AreEqual("90.00",grid.ListGridRows[row].Cells[4].Text);
					grid.ListGridRows[row].Cells[4].Text="";
					AccessRig.Call(formProcCodes,"gridMain_CellLeave",null,new ODGridClickEventArgs(4,row,MouseButtons.Left));
					Assert.AreEqual("",grid.ListGridRows[GetRow(grid)].Cells[4].Text);
					AccessRig.Call(formProcCodes,"SynchAndFillListFees",true);
				});
				Assert.AreEqual("90 -1 -1",string.Join(" ",new[] { dateAsOf.AddDays(-1),dateAsOf,dateAsOf.AddDays(1) }
					.Select(x => Fees.GetAmount(_procedureCode.CodeNum,feeSched.FeeSchedNum,0,0,dateAsOf:x).ToStringNetFx("0"))),"Global: "+isGlobal);
			}
		}

		///<summary>A provider without a fee of their own sees the clinic's. Clearing it there deleted the clinic's fee, for every provider.</summary>
		[TestMethod]
		public void ProcedureCodes_AFeeClearedForAProvider_LeavesTheClinicsFee() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.EasyNoClinics,"0"),(PrefName.ShowFeeSchedGroups,"0"));
			long clinicNum=ClinicT.CreateClinic(AccessRig.NewName("Clinic ")).ClinicNum;
			long provNum=ProviderT.CreateProvider(AccessRig.NewName("P").Substring(0,8));
			FeeSched feeSched=NewFeeSched(isGlobal:false,0);
			FeeT.CreateFee(feeSched.FeeSchedNum,_procedureCode.CodeNum,100);
			FeeT.CreateFee(feeSched.FeeSchedNum,_procedureCode.CodeNum,90,clinicNum);
			AccessRig.Run(() => {
				using FormProcCodes formProcCodes=new FormProcCodes();
				formProcCodes.CreateControl();
				AccessRig.Call(formProcCodes,"FormProcCodes_Load");
				AccessRig.Get<ComboBoxClinicPicker>(formProcCodes,"comboClinic1").ClinicNumSelected=clinicNum;
				AccessRig.Get<OpenPmsDental.UI.ComboBox>(formProcCodes,"comboProvider1").SelectedIndex=AccessRig.Get<List<Provider>>(formProcCodes,"_listProviders").FindIndex(x => x.ProvNum==provNum)+1;
				Fill(formProcCodes,feeSched);
				GridOD grid=AccessRig.Get<GridOD>(formProcCodes,"gridMain");
				int row=GetRow(grid);
				Assert.AreEqual("90.00",grid.ListGridRows[row].Cells[4].Text);
				grid.ListGridRows[row].Cells[4].Text="";
				AccessRig.Call(formProcCodes,"gridMain_CellLeave",null,new ODGridClickEventArgs(4,row,MouseButtons.Left));
				Assert.AreEqual("",grid.ListGridRows[GetRow(grid)].Cells[4].Text);
				AccessRig.Call(formProcCodes,"SynchAndFillListFees",true);
			});
			DataTable table=DataCore.GetTable("SELECT ClinicNum,ProvNum,Amount FROM fee WHERE FeeSched="+POut.Long(feeSched.FeeSchedNum)+" ORDER BY ClinicNum,ProvNum");
			Assert.AreEqual("0 0 100, "+clinicNum+" 0 90, "+clinicNum+" "+provNum+" -1",
				string.Join(", ",table.Select().Select(x => x["ClinicNum"]+" "+x["ProvNum"]+" "+PIn.Double(x["Amount"].ToString()).ToStringNetFx("0"))));
		}

		///<summary>No to the question closed the window, and what was changed in it was gone.</summary>
		[TestMethod]
		public void EditFeeScheduleGroup_NoToDelete_StaysOpen() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.EasyNoClinics,"0"));
			FeeSchedGroup feeSchedGroup=new FeeSchedGroup { Description="Group",FeeSchedNum=NewFeeSched(isGlobal:false,0).FeeSchedNum,
				ClinicNums=ClinicT.CreateClinic(AccessRig.NewName("Clinic ")).ClinicNum.ToString() };
			FeeSchedGroups.Insert(feeSchedGroup);
			foreach(bool isYes in new[] { false,true }) {
				AccessRig.Run(() => {
					using FormFeeSchedGroupEdit formFeeSchedGroupEdit=new FormFeeSchedGroupEdit(feeSchedGroup);
					AccessRig.Call(formFeeSchedGroupEdit,"FormFeeSchedGroupEdit_Load");
					AccessRig.Call(formFeeSchedGroupEdit,"butDelete_Click");
					Assert.AreEqual(isYes ? DialogResult.Cancel : DialogResult.None,formFeeSchedGroupEdit.DialogResult);
				},new[] { isYes ? DialogResult.Yes : DialogResult.No });
				Assert.AreEqual(isYes ? "0" : "1",DataCore.GetScalar("SELECT COUNT(*) FROM feeschedgroup WHERE FeeSchedGroupNum="+POut.Long(feeSchedGroup.FeeSchedGroupNum)));
			}
		}
	}
}
