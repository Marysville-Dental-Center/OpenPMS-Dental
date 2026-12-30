// Setup lists, part 2, bug 25 of section 9 (docs/specs/api-setup-lists-2.md), and the same in lists of other areas: showing a list that keeps its rows' places writes nothing, for whoever looks, and a move
// numbers the whole list. The windows are driven (WindowRig) on this run's scratch database, whose places have a hole and one place twice. Synthetic rows only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.SetupLists;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class SetupListOrderDbTests {
		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
		}

		private static string Read(string command) {
			return string.Join("|",DataCore.GetTable(command).Rows.Cast<DataRow>().Select(x => string.Join(",",x.ItemArray)));
		}

		///<summary>Opens the window, runs show, and says whether the table is as it was.</summary>
		private static void AssertShowsOnly(string table,Func<OpenPmsDental.FormODBase> funcMake,Action<OpenPmsDental.FormODBase> actionShow) {
			string before=Read("SELECT * FROM "+table);
			WindowRig.Run(() => {
				using OpenPmsDental.FormODBase formODBase=funcMake();
				Assert.AreNotEqual(IntPtr.Zero,formODBase.Handle);
				actionShow(formODBase);
			});
			Assert.AreEqual(before,Read("SELECT * FROM "+table),table);
		}

		[TestMethod]
		public void Mounts_ShownWithHoles_NothingIsWritten_AMoveNumbersThem() {
			DataCore.NonQ("DELETE FROM mountdef");
			List<MountDef> listMountDefs=new[] { ("A",0),("B",5),("C",5),("D",9) }.Select(x => new MountDef { Description=x.Item1,ItemOrder=x.Item2,Width=10,Height=10,ScaleValue="" }).ToList();
			listMountDefs.ForEach(x => MountDefs.Insert(x));
			AssertShowsOnly("mountdef",() => new OpenPmsDental.FormMountDefs(),x => WindowRig.Call(x,"FormMountDefs_Load"));
			MountDefs.RefreshCache();
			List<MountDef> listShown=MountDefs.GetDeepCopy();
			MountDefs.Move(listShown,3,isUp:true);
			string order=string.Join(",",new[] { listShown[0],listShown[1],listShown[3],listShown[2] }.Select((x,i) => x.Description+i));
			Assert.AreEqual(order,string.Join(",",DataCore.GetTable("SELECT CONCAT(Description,ItemOrder) FROM mountdef ORDER BY ItemOrder").Rows.Cast<DataRow>().Select(x => x[0])));
		}

		[TestMethod]
		public void PatientFields_ShownWithHoles_NothingIsWritten_AMoveNumbersThem() {
			DataCore.NonQ("DELETE FROM patfielddef");
			foreach((string name,int place) in new[] { ("Synthetic A",0),("Synthetic B",4),("Synthetic C",8) }) {
				PatFieldDefs.Insert(new PatFieldDef { FieldName=name,ItemOrder=place,PickList="",FieldType=PatFieldType.Text });
			}
			PatFieldDefs.RefreshCache();
			AssertShowsOnly("patfielddef",() => new OpenPmsDental.FormPatFieldDefs(),x => {
				WindowRig.Call(x,"FormPatFieldDefs_Load");
				x.GetType().GetMethod("FormPatFieldDefs_FormClosing",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!
					.Invoke(x,new object?[] { null,new System.Windows.Forms.FormClosingEventArgs(System.Windows.Forms.CloseReason.UserClosing,false) });
			});
			PatFieldDefs.Move(PatFieldDefs.GetDeepCopy(),0,isUp:false);
			Assert.AreEqual("Synthetic B,0|Synthetic A,1|Synthetic C,2",Read("SELECT FieldName,ItemOrder FROM patfielddef ORDER BY ItemOrder"));
		}

		[TestMethod]
		public void AppointmentFields_ShownWithHoles_NothingIsWritten_AMoveIsSavedAtTheClose() {
			DataCore.NonQ("DELETE FROM apptfielddef");
			foreach((string name,int place) in new[] { ("Synthetic A",0),("Synthetic B",4),("Synthetic C",8) }) {
				ApptFieldDefs.Insert(new ApptFieldDef { FieldName=name,ItemOrder=place,PickList="",FieldType=ApptFieldType.Text });
			}
			void Close(object form) {
				form.GetType().GetMethod("FormApptFieldDefs_FormClosing_1",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!
					.Invoke(form,new object?[] { null,new System.Windows.Forms.FormClosingEventArgs(System.Windows.Forms.CloseReason.UserClosing,false) });
			}
			AssertShowsOnly("apptfielddef",() => new OpenPmsDental.FormApptFieldDefs(),x => {
				WindowRig.Call(x,"FormApptFieldDefs_Load");
				Close(x);
			});
			WindowRig.Run(() => {
				using OpenPmsDental.FormApptFieldDefs formApptFieldDefs=new OpenPmsDental.FormApptFieldDefs();
				Assert.AreNotEqual(IntPtr.Zero,formApptFieldDefs.Handle);
				WindowRig.Call(formApptFieldDefs,"FormApptFieldDefs_Load");
				dynamic listMain=WindowRig.Get<object>(formApptFieldDefs,"listMain");
				listMain.SelectedIndex=2;
				WindowRig.Call(formApptFieldDefs,"butUp_Click");
				Close(formApptFieldDefs);
			});
			Assert.AreEqual("Synthetic A,0|Synthetic C,1|Synthetic B,2",Read("SELECT FieldName,ItemOrder FROM apptfielddef ORDER BY ItemOrder"));
		}

		[TestMethod]
		public void ProcedureButtonsAndChartViews_AMoveNumbersTheList_AndNoWindowSavesPlacesAsItFills() {
			long category=900110;
			foreach((string name,int place) in new[] { ("A",3),("B",3),("C",7) }) {
				ProcButtons.Insert(new ProcButton { Description=name,Category=category,ButtonImage="",ItemOrder=place });
			}
			ProcButtons.RefreshCache();
			ProcButtons.Move(ProcButtons.GetForCat(category),2,isUp:true);
			Assert.AreEqual("0,1,2",string.Join(",",DataCore.GetTable("SELECT ItemOrder FROM procbutton WHERE Category=900110 ORDER BY ItemOrder").Rows.Cast<DataRow>().Select(x => x[0])));
			Assert.AreEqual("C",Read("SELECT Description FROM procbutton WHERE Category=900110 AND ItemOrder=1"));
			DataCore.NonQ("DELETE FROM chartview");
			foreach((string name,int place) in new[] { ("A",0),("B",6),("C",9) }) {
				ChartViews.Insert(new ChartView { Description=name,ItemOrder=place });
			}
			ChartViews.RefreshCache();
			ChartViews.Move(ChartViews.GetDeepCopy(),0,1);
			Assert.AreEqual("B,0|A,1|C,2",Read("SELECT Description,ItemOrder FROM chartview ORDER BY ItemOrder"));
			string root=AppContext.BaseDirectory;
			while(!System.IO.File.Exists(System.IO.Path.Combine(root,"OpenDental.Local.slnf"))) {
				root=System.IO.Path.GetDirectoryName(root)!;
			}
			string Method(string file,string method,string methodNext) {
				string text=System.IO.File.ReadAllText(System.IO.Path.Combine(root,"OpenPmsDental",file));
				int index=text.IndexOf(method,StringComparison.Ordinal);
				Assert.IsTrue(index>0,method);
				return text.Substring(index,text.IndexOf(methodNext,index,StringComparison.Ordinal)-index);
			}
			StringAssert.DoesNotMatch(Method("Forms/FormProcButtons.cs","private void FillButtons(){","private void listViewButtons_DoubleClick("),new System.Text.RegularExpressions.Regex(@"\.Update\("));
			StringAssert.DoesNotMatch(Method("Forms/FormCertificationSetup.cs","private void FillGrid(){","private void listBoxCategories_"),new System.Text.RegularExpressions.Regex("SetOrder"));
			StringAssert.DoesNotMatch(Method("Main Modules/ControlChart.cs","private void FillChartViewsGrid(","gridChartViews.EndUpdate()"),new System.Text.RegularExpressions.Regex(@"ItemOrder=|ChartViews\.Update\(|SyncChartViewItemOrders"));
		}

		#region Lists of other areas
		///<summary>Opens the window and closes it, and the table is as it was; then opens it again, selects the row at index and clicks the button.</summary>
		private static void ShowThenMove(string table,string load,Func<OpenPmsDental.FormODBase> funcMake,Action<OpenPmsDental.FormODBase> actionSelect,string button,string close="") {
			void Open(OpenPmsDental.FormODBase formODBase) {
				WindowRig.Call(formODBase,load);
			}
			void Close(OpenPmsDental.FormODBase formODBase) {
				if(close!="") {
					System.Reflection.MethodInfo methodInfo=formODBase.GetType().GetMethod(close,System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!;
					methodInfo.Invoke(formODBase,new object?[] { null,new System.Windows.Forms.FormClosingEventArgs(System.Windows.Forms.CloseReason.UserClosing,false) });
				}
			}
			AssertShowsOnly(table,funcMake,x => {
				Open(x);
				Close(x);
			});
			WindowRig.Run(() => {
				using OpenPmsDental.FormODBase formODBase=funcMake();
				Assert.AreNotEqual(IntPtr.Zero,formODBase.Handle);
				Open(formODBase);
				actionSelect(formODBase);
				WindowRig.Call(formODBase,button);
			});
		}

		private static Action<OpenPmsDental.FormODBase> SelectInGrid(int index,string grid="gridMain") {
			return x => {
				dynamic gridOD=WindowRig.Get<object>(x,grid);
				gridOD.SetSelected(index,true);
			};
		}

		private static string ReadOrder(string table,string description,string where="") {
			return Read("SELECT "+description+",ItemOrder FROM "+table+" "+where+" ORDER BY ItemOrder");
		}

		///<summary>api-appointments.md.</summary>
		[TestMethod]
		public void AppointmentViews_ShownWithHoles_NothingIsWritten_AMoveNumbersThem() {
			DataCore.NonQ("DELETE FROM apptview");
			foreach((string name,int place) in new[] { ("A",0),("B",4),("C",4),("D",9) }) {
				ApptViews.Insert(new ApptView { Description=name,ItemOrder=place,RowsPerIncr=1 });
			}
			ApptViews.RefreshCache();
			ShowThenMove("apptview","FormApptViews_Load",() => new OpenPmsDental.FormApptViews(),x => {
				dynamic listViews=WindowRig.Get<object>(x,"listViews");
				listViews.SelectedIndex=3;
			},"butUp_Click");
			string order=ReadOrder("apptview","Description");
			StringAssert.StartsWith(order,"A,0|");
			StringAssert.Contains(order,"|D,2|");
			StringAssert.EndsWith(order,",3");
		}

		///<summary>api-insurance-setup.md.</summary>
		[TestMethod]
		public void FilingCodes_ShownWithHoles_NothingIsWritten_AMoveNumbersThem() {
			DataCore.NonQ("DELETE FROM insfilingcode");
			foreach((string name,int place) in new[] { ("A",0),("B",4),("C",9) }) {
				OpenPmsDentalBusiness.Crud.InsFilingCodeCrud.Insert(new InsFilingCode { Descript=name,EclaimCode="CI",ItemOrder=place });
			}
			InsFilingCodes.RefreshCache();
			ShowThenMove("insfilingcode","FormInsFilingCodes_Load",() => new OpenPmsDental.FormInsFilingCodes(),SelectInGrid(0),"butDown_Click");
			Assert.AreEqual("B,0|A,1|C,2",ReadOrder("insfilingcode","Descript"));
		}

		///<summary>api-insurance-setup.md, bug 69: it took the number of codes, so after a deletion the place of another one.</summary>
		[TestMethod]
		public void FilingCodes_ANewOneAfterADeletion_GoesAfterEveryOther() {
			DataCore.NonQ("DELETE FROM insfilingcode");
			foreach((string name,int place) in new[] { ("A",0),("B",1),("C",2) }) {
				OpenPmsDentalBusiness.Crud.InsFilingCodeCrud.Insert(new InsFilingCode { Descript=name,EclaimCode="CI",ItemOrder=place });
			}
			DataCore.NonQ("DELETE FROM insfilingcode WHERE Descript='B'");
			InsFilingCodes.RefreshCache();
			InsFilingCode? insFilingCode=null;
			WindowRig.Run(() => {
				using OpenPmsDental.FormInsFilingCodes formInsFilingCodes=new OpenPmsDental.FormInsFilingCodes();
				Assert.AreNotEqual(IntPtr.Zero,formInsFilingCodes.Handle);
				WindowRig.Call(formInsFilingCodes,"FormInsFilingCodes_Load");
				insFilingCode=(InsFilingCode)formInsFilingCodes.GetType().GetMethod("MakeNew",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!
					.Invoke(formInsFilingCodes,null)!;
			});
			Assert.AreEqual(3,insFilingCode!.ItemOrder);
		}

		///<summary>api-insurance-setup.md, bug 71: categories at one place came in whatever order the database gave them, and a new plan's benefits go to the first one of a kind.</summary>
		[TestMethod]
		public void InsuranceCategories_AtOnePlace_AreInTheOrderOfTheirNumbers() {
			try {
				foreach(int number in Enumerable.Range(0,200).Select(x => 800000+x*37%200)) {
					DataCore.NonQ("INSERT INTO covcat (CovCatNum,Description,DefaultPercent,CovOrder,IsHidden,EbenefitCat) VALUES ("+POut.Int(number)+",'Example "+POut.Int(number)+"',-1,500,0,0)");
				}
				CovCats.RefreshCache();
				List<long> listNums=CovCats.GetWhere(x => x.CovOrder==500).Select(x => x.CovCatNum).ToList();
				CollectionAssert.AreEqual(Enumerable.Range(800000,200).Select(x => (long)x).ToList(),listNums);
			}
			finally {
				DataCore.NonQ("DELETE FROM covcat WHERE CovCatNum BETWEEN 800000 AND 800199");
				CovCats.RefreshCache();
			}
		}

		///<summary>api-insurance-setup.md, bug 70: a plan that was combined or deleted elsewhere stopped Combine Plans with an error of the program; a carrier was left out without a word.</summary>
		[TestMethod]
		public void PlansAndCarriers_CombinedAfterOneIsGone_SaysSo_AndTheListIsReadAgain() {
			Carrier[] arrayCarriers=new[] { "Example Gone A","Example Gone B" }.Select(x => CarrierT.CreateCarrier(x)).ToArray();
			InsPlan[] arrayInsPlans=arrayCarriers.Select(x => InsPlanT.CreateInsPlan(x.CarrierNum)).ToArray();
			AssertSaysGone(() => new OpenPmsDental.FormInsPlans(),"FormInsTemplates_Load","DELETE FROM insplan WHERE PlanNum="+POut.Long(arrayInsPlans[1].PlanNum),"butMerge_Click","plans",1);
			AssertSaysGone(() => new OpenPmsDental.FormCarriers(),"FormCarriers_Load","DELETE FROM carrier WHERE CarrierNum="+POut.Long(arrayCarriers[1].CarrierNum),"butCombine_Click","carriers",1);
			Assert.IsNotNull(InsPlans.GetPlan(arrayInsPlans[0].PlanNum,null));
		}

		private static void AssertSaysGone(Func<OpenPmsDental.FormODBase> funcMake,string load,string command,string press,string records,int rowsAfter) {
			int rows=0;
			List<string> listMessages=WindowRig.Run(() => {
				using OpenPmsDental.FormODBase form=funcMake();
				Assert.AreNotEqual(IntPtr.Zero,form.Handle);
				((System.Windows.Forms.TextBoxBase)WindowRig.Get<object>(form,"textCarrier")).Text="Example Gone";
				WindowRig.Call(form,load);
				SelectInGrid(0)(form);
				SelectInGrid(1)(form);
				DataCore.NonQ(command);
				Carriers.RefreshCache();
				WindowRig.Call(form,press);
				dynamic gridOD=WindowRig.Get<object>(form,"gridMain");
				rows=gridOD.ListGridRows.Count;
			},form => {
				if(!form.Controls.Cast<System.Windows.Forms.Control>().Any(x => x.Text.StartsWith("Combine all these carriers",StringComparison.Ordinal))) {
					return false;
				}
				form.BeginInvoke(new Action(() => ((System.Windows.Forms.Button)form.Controls.Find("butOK",true).Single()).PerformClick()));
				return true;
			});
			StringAssert.Contains(string.Join("|",listMessages),"Somebody else has just combined or deleted one of these "+records+".");
			Assert.AreEqual(rowsAfter,rows,records);
		}

		///<summary>api-setup-lists-2.md, bug 29: a new button took the number of buttons as its place, and one moved to another category the number of buttons there.</summary>
		[TestMethod]
		public void ProcedureButtons_ANewAndAMovedOneAfterADeletion_GoAfterEveryOther() {
			DataCore.NonQ("DELETE FROM procbutton");
			foreach((string name,long category,int place) in new[] { ("A",900010L,0),("B",900010L,1),("C",900010L,2),("D",900011L,7),("E",900011L,3) }) {
				ProcButtons.Insert(new ProcButton { Description=name,Category=category,ItemOrder=place,ButtonImage="" });
			}
			DataCore.NonQ("DELETE FROM procbutton WHERE Description='B'");
			ProcButtons.RefreshCache();
			ProcButton procButtonNew=new ProcButton { Description="N",Category=900010,ButtonImage="" };
			new ProcButtonEdit(procButtonNew,new ProcButtonCodeVisit[0],new long[0]).Save(new List<ProcButtonCodeVisit>(),new List<long>());
			ProcButtons.RefreshCache();
			ProcButton procButtonMoved=ProcButtons.GetForCat(900011).Single(x => x.Description=="E").Copy();
			ProcButtonEdit procButtonEdit=new ProcButtonEdit(procButtonMoved,new ProcButtonCodeVisit[0],new long[0]);
			procButtonMoved.Category=900010;
			procButtonEdit.Save(new List<ProcButtonCodeVisit>(),new List<long>());
			Assert.AreEqual("A,0|C,2|D,7|N,8|E,9",ReadOrder("procbutton","Description"));
			DataCore.NonQ("DELETE FROM procbutton");
			ProcButtons.RefreshCache();
		}

		[TestMethod]
		public void Supplies_ShownWithEqualPlaces_NothingIsWritten_AMoveNumbersTheCategory_HiddenOnesToo() {
			DataCore.NonQ("DELETE FROM supply");
			long category=DefT.CreateDefinition(DefCat.SupplyCats,"Synthetic supplies").DefNum;
			Defs.RefreshCache();
			foreach((string name,int place,bool isHidden) in new[] { ("A",0,false),("B",3,false),("H",3,true),("C",3,false),("D",8,false) }) {
				Supplies.Insert(new Supply { Descript=name,Category=category,ItemOrder=place,IsHidden=isHidden,CatalogNumber="",BarCodeOrID="" });
			}
			ShowThenMove("supply","FormSupplies_Load",() => new OpenPmsDental.FormSupplies(),SelectInGrid(2),"butUp_Click");//C, above B
			Assert.AreEqual("A,0|H,1|C,2|B,3|D,4",ReadOrder("supply","Descript"));
			ShowThenMove("supply","FormSupplies_Load",() => new OpenPmsDental.FormSupplies(),SelectInGrid(0),"butDown_Click");//A, below C
			Assert.AreEqual("C,0|A,1|H,2|B,3|D,4",ReadOrder("supply","Descript"));
			Supply supplyNew=new Supply { Descript="N",Category=category,ItemOrder=3,CatalogNumber="",BarCodeOrID="" };
			Supplies.Insert(supplyNew);
			Supplies.PlaceNew(supplyNew,PIn.Long(Read("SELECT SupplyNum FROM supply WHERE Descript='B'")));
			Assert.AreEqual("C,0|A,1|H,2|N,3|B,4|D,5",ReadOrder("supply","Descript"));
		}

		///<summary>api-setup-lists-1.md: closing Definitions wrote, and logged, every definition whose category has a hole.</summary>
		[TestMethod]
		public void Definitions_OpenedAndClosed_NothingIsWrittenOrLogged_AMoveNumbersTheCategory() {
			DataCore.NonQ("DELETE FROM definition WHERE Category="+(int)DefCat.ContactCategories);
			foreach((string name,int place) in new[] { ("A",0),("B",4),("C",9) }) {
				Defs.Insert(new Def { Category=DefCat.ContactCategories,ItemName=name,ItemOrder=place,ItemValue="" });
			}
			Defs.RefreshCache();
			string countLines=Read("SELECT COUNT(*) FROM securitylog");
			ShowThenMove("definition","FormDefinitions_Load",() => new OpenPmsDental.FormDefinitions(DefCat.ContactCategories),x => {
				Assert.AreEqual(countLines,Read("SELECT COUNT(*) FROM securitylog"));
				SelectInGrid(2,"gridDefs")(x);
			},"butUp_Click","FormDefinitions_Closing");
			Assert.AreEqual("A,0|C,1|B,2",ReadOrder("definition","ItemName","WHERE Category="+(int)DefCat.ContactCategories));
			Assert.AreEqual((PIn.Int(countLines)+2).ToString(),Read("SELECT COUNT(*) FROM securitylog"),"A line for each that moved.");
		}

		///<summary>api-chart-clinical.md, 51.</summary>
		[TestMethod]
		public void OrthodonticHardwareAndPrescriptions_ShownWithHoles_NothingIsWritten_AMoveNumbersThem() {
			DataCore.NonQ("DELETE FROM orthohardwarespec");
			DataCore.NonQ("DELETE FROM orthorx");
			foreach((string name,int place) in new[] { ("A",0),("B",4),("C",9) }) {
				long orthoHardwareSpecNum=OrthoHardwareSpecs.Insert(new OrthoHardwareSpec { Description=name,ItemOrder=place });
				OrthoRxs.Insert(new OrthoRx { Description=name,ItemOrder=place,OrthoHardwareSpecNum=orthoHardwareSpecNum,ToothRange="8" });
			}
			OrthoHardwareSpecs.RefreshCache();
			OrthoRxs.RefreshCache();
			ShowThenMove("orthohardwarespec","FormOrthoHardwareSpecs_Load",() => new OpenPmsDental.FormOrthoHardwareSpecs(),SelectInGrid(2),"butUp_Click");
			Assert.AreEqual("A,0|C,1|B,2",ReadOrder("orthohardwarespec","Description"));
			ShowThenMove("orthorx","FormOrthoRxSetup_Load",() => new OpenPmsDental.FormOrthoRxSetup(),SelectInGrid(0),"butDown_Click");
			Assert.AreEqual("B,0|A,1|C,2",ReadOrder("orthorx","Description"));
		}

		///<summary>The list stopped with an error, and so did the prescription's own window.</summary>
		[TestMethod]
		public void AnOrthodonticPrescription_WhoseSpecificationIsGone_IsInTheListAndOpens() {
			DataCore.NonQ("DELETE FROM orthohardwarespec");
			DataCore.NonQ("DELETE FROM orthorx");
			OrthoRx orthoRx=new OrthoRx { Description="Upper brackets",OrthoHardwareSpecNum=987654321,ToothRange="8" };
			OrthoRxs.Insert(orthoRx);
			OrthoHardwareSpecs.RefreshCache();
			OrthoRxs.RefreshCache();
			WindowRig.Run(() => {
				using OpenPmsDental.FormOrthoRxSetup formOrthoRxSetup=new OpenPmsDental.FormOrthoRxSetup();
				Assert.AreNotEqual(IntPtr.Zero,formOrthoRxSetup.Handle);
				WindowRig.Call(formOrthoRxSetup,"FormOrthoRxSetup_Load");
				dynamic gridOD=WindowRig.Get<object>(formOrthoRxSetup,"gridMain");
				Assert.AreEqual(1,(int)gridOD.ListGridRows.Count);
				using OpenPmsDental.FormOrthoRxEdit formOrthoRxEdit=new OpenPmsDental.FormOrthoRxEdit { OrthoRxCur=orthoRx };
				Assert.AreNotEqual(IntPtr.Zero,formOrthoRxEdit.Handle);
				WindowRig.Call(formOrthoRxEdit,"FormOrthoRxEdit_Load");
				Assert.AreEqual("Upper brackets",WindowRig.Get<System.Windows.Forms.Control>(formOrthoRxEdit,"textDescription").Text);
			});
		}

		///<summary>api-chart-clinical.md, 51: also from a chart, by a user who may not change the list.</summary>
		[TestMethod]
		public void Problems_ShownWithHoles_NothingIsWritten_AMoveNumbersThem() {
			DataCore.NonQ("DELETE FROM diseasedef");
			foreach((string name,int place) in new[] { ("A",0),("B",4),("C",4),("D",9) }) {
				DiseaseDefs.Insert(new DiseaseDef { DiseaseName=name,ICD9Code="",Icd10Code="",SnomedCode="",ItemOrder=place });
			}
			DiseaseDefs.RefreshCache();
			AssertShowsOnly("diseasedef",() => new OpenPmsDental.FormDiseaseDefs { IsSelectionMode=true },x => WindowRig.Call(x,"FormDiseaseDefs_Load"));
			AssertShowsOnly("diseasedef",() => new OpenPmsDental.FormDiseaseDefs(),x => WindowRig.Call(x,"FormDiseaseDefs_Load"));
			WindowRig.Run(() => {
				using OpenPmsDental.FormDiseaseDefs formDiseaseDefs=new OpenPmsDental.FormDiseaseDefs();
				Assert.AreNotEqual(IntPtr.Zero,formDiseaseDefs.Handle);
				WindowRig.Call(formDiseaseDefs,"FormDiseaseDefs_Load");
				SelectInGrid(3)(formDiseaseDefs);
				WindowRig.Call(formDiseaseDefs,"butUp_Click");
				formDiseaseDefs.GetType().GetMethod("FormDiseaseDefs_FormClosing",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!
					.Invoke(formDiseaseDefs,new object?[] { null,new System.Windows.Forms.FormClosingEventArgs(System.Windows.Forms.CloseReason.UserClosing,false) });
			});
			Assert.AreEqual("A,0|B,1|D,2|C,3",ReadOrder("diseasedef","DiseaseName"));
		}
		#endregion Lists of other areas

		[TestMethod]
		public void ANewRow_GoesLast_WhateverHolesThereAre() {
			Assert.AreEqual(0,ListOrder.GetNext(new int[0]));
			Assert.AreEqual(10,ListOrder.GetNext(new[] { 0,9,4 }));
			Assert.AreEqual(int.MaxValue,ListOrder.GetNext(new[] { 3,int.MaxValue }));
		}
	}
}
