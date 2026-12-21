// GRID-RESIZE-2 (docs/specs/grid-column-resize.md, section 6): the gallery of every list's resizable columns, a WPF list outside the CRM.
// Select Patient (FrmPatientSelect) with synthetic patients, drawn without showing it at 100% and 150%: "resized", Last Name fitted by a
// double-click on its edge and Hm Phone dragged 40 wider; "wider", Wk Phone dragged 500 wider (wider than the list: the horizontal scroll
// bar). Opt-in: OPMS_GRIDRESIZE2_GALLERY names the folder; each state's before picture (before/) is the window as it opens, its after
// picture (after/) the list resized. The WinForms part: tests/UiRefreshTests/GridResizeGallery.cs. Synthetic data only, no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class GridResizeWpfGallery {
		public const string VARIABLE_FOLDER="OPMS_GRIDRESIZE2_GALLERY";

		[TestMethod]
		public void Gallery_SelectPatient_ResizedColumns_At100And150() {
			string? folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrWhiteSpace(folder)) {
				Assert.Inconclusive("Opt-in: set "+VARIABLE_FOLDER+" to a folder.");
			}
			Directory.CreateDirectory(Path.Combine(folder,"before"));
			Directory.CreateDirectory(Path.Combine(folder,"after"));
			WpfGalleryKit.RunSta(() => {
				if(!WpfGalleryKit.RendersWpf()) {
					Assert.Inconclusive("WPF draws nothing in this session (disconnected or locked).");
				}
				foreach(string state in new[] { "resized","wider" }) {
					foreach(float scale in new[] { 1f,1.5f }) {
						string name="gridresize-patientselect-"+state+"-"+(int)Math.Round(scale*100)+".png";
						WpfGalleryKit.Render(Build(state,isResized:false),Path.Combine(folder,"before",name),scale);
						WpfGalleryKit.Render(Build(state,isResized:true),Path.Combine(folder,"after",name),scale);
					}
				}
			});
		}

		[TestMethod]
		public void SelectPatient_ColumnsResize() {
			WpfGalleryKit.RunSta(() => {
				FrmPatientSelect frmPatientSelect=Build("wider",isResized:true);
				WpfControls.UI.Grid grid=(WpfControls.UI.Grid)frmPatientSelect.FindName("gridMain");
				Assert.IsTrue(grid.ColumnsResizable,"Select Patient's list is resizable without a setting of its own");
				Assert.AreEqual(600,grid.Columns[3].State.Width,"Wk Phone dragged 500 wider");
			});
		}

		private static FrmPatientSelect Build(string state,bool isResized) {
			if(OpenPmsDentalBusiness.Prefs.DictIsNull()) {//No database: the window's defaults, as the other no-database galleries build windows.
				List<OpenPmsDentalBusiness.Pref> listPrefs=new List<OpenPmsDentalBusiness.Pref>();
				foreach(OpenPmsDentalBusiness.PrefName prefName in Enum.GetValues(typeof(OpenPmsDentalBusiness.PrefName))) {
					listPrefs.Add(new OpenPmsDentalBusiness.Pref { PrefName=prefName.ToString(),ValueString="0" });//0: false, zero, none
				}
				OpenPmsDentalBusiness.Prefs.FillCacheFromTable(OpenPmsDentalBusiness.Crud.PrefCrud.ListToTable(listPrefs));
				OpenPmsDentalBusiness.Clinics.FillCacheFromTable(OpenPmsDentalBusiness.Crud.ClinicCrud.ListToTable(new List<OpenPmsDentalBusiness.Clinic>()));
			}
			else {//a cache another test filled in part: its values stay, the missing names get the same defaults
				foreach(OpenPmsDentalBusiness.PrefName prefName in Enum.GetValues(typeof(OpenPmsDentalBusiness.PrefName))) {
					if(!OpenPmsDentalBusiness.Prefs.GetContainsKey(prefName.ToString())) {
						OpenPmsDentalBusiness.Prefs.UpdateValueForKey(new OpenPmsDentalBusiness.Pref { PrefName=prefName.ToString(),ValueString="0" });
					}
				}
			}
			FrmPatientSelect frmPatientSelect=new FrmPatientSelect();
			foreach(string name in new[] { "labelCountry","textCountry","labelRegKey","textRegKey" }) {//hidden as the window's Load hides them
				object? control=frmPatientSelect.FindName(name);
				Assert.IsNotNull(control,name+" is in the window.");
				control!.GetType().GetProperty("Visible",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Public)!.SetValue(control,false);
			}
			WpfControls.UI.Grid grid=(WpfControls.UI.Grid)frmPatientSelect.FindName("gridMain");
			grid.BeginUpdate();
			grid.Columns.Clear();
			foreach((string heading,int width) in new[] { ("Last Name",100),("First Name",90),("Hm Phone",100),("Wk Phone",100),("Wireless Ph",100),("Birthdate",80) }) {
				grid.Columns.Add(new WpfControls.UI.GridColumn(heading,width));
			}
			grid.ListGridRows.Clear();
			foreach(string[] arrayCells in new[] {
				new[] { "Example-Sampleton","Jane","(555)555-0123","(555)555-0147","(555)555-0188","1992-03-04" },
				new[] { "Sample","Sam","(555)555-0176","","","1975-11-20" },
				new[] { "Specimen","Alexandra","(555)555-0102","(555)555-0119","","2001-06-15" } })
			{
				WpfControls.UI.GridRow gridRow=new WpfControls.UI.GridRow();
				foreach(string text in arrayCells) {
					gridRow.Cells.Add(new WpfControls.UI.GridCell(text));
				}
				grid.ListGridRows.Add(gridRow);
			}
			grid.EndUpdate();
			if(!isResized) {
				return frmPatientSelect;
			}
			Size size=new Size(frmPatientSelect.Width,frmPatientSelect.Height);
			frmPatientSelect.Measure(size);
			frmPatientSelect.Arrange(new Rect(size));
			frmPatientSelect.UpdateLayout();
			if(state=="resized") {
				grid.ResizeMouseDownAt(grid.Columns[0].State.Right,2);
				Drag(grid,2,40);
			}
			else {
				Drag(grid,3,500);
			}
			frmPatientSelect.UpdateLayout();
			return frmPatientSelect;
		}

		private static void Drag(WpfControls.UI.Grid grid,int col,int dx) {
			int right=grid.Columns[col].State.Right;
			Assert.IsTrue(grid.ResizeMouseDownAt(right,1),"the edge of column "+col+" at "+right+" (list "+grid.ActualWidth+" wide)");
			grid.ResizeMouseMoveTo(right+dx,isLeftPressed:true);
			grid.ResizeMouseUp();
		}
	}
}
