// Setup lists, part 2, bug 25 of section 9 (docs/specs/api-setup-lists-2.md): showing a list that keeps its rows' places writes nothing, for whoever looks, and a move
// numbers the whole list. The windows are driven (WindowRig) on this run's scratch database, whose places have a hole and one place twice. Synthetic rows only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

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

		[TestMethod]
		public void ANewRow_GoesLast_WhateverHolesThereAre() {
			Assert.AreEqual(0,ListOrder.GetNext(new int[0]));
			Assert.AreEqual(10,ListOrder.GetNext(new[] { 0,9,4 }));
			Assert.AreEqual(int.MaxValue,ListOrder.GetNext(new[] { 3,int.MaxValue }));
		}
	}
}
