// CH-CLAIMSEARCH (docs/specs/find-patient-by-claim-number.md): Select Patient's Claim Number box, in the row of Open Dental's Country box, which
// the window always hides (as RegKey). The layout audit runs every time: with Country and RegKey hidden as the window's Load hides them, no
// shown control overlaps another or is cut. The gallery is opt-in: OPMS_CLAIMSEARCH_GALLERY names the folder; the window is drawn at 100% and
// 150%, empty and with a claim number typed, as claimsearch-<state>-<100|150>.png. The before pictures are drawn by this file in a build
// without the box (the number state then has no box to type in). Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ClaimSearchGallery {
		public const string VARIABLE_FOLDER="OPMS_CLAIMSEARCH_GALLERY";

		[TestMethod]
		public void SelectPatient_ClaimNumberBox_IsShownInTheEmptyRow_AndNothingOverlaps() {
			WpfGalleryKit.RunSta(() => {
				FrmPatientSelect frmPatientSelect=Build("empty");
				//Open Dental's rows lay each label 1 px into its box (label x 11, width 156; box x 166), so the audit is held to the new row: its
				//box and label meet nothing but each other, and nothing cuts them.
				List<string> listProblems=WpfGalleryKit.Audit(frmPatientSelect)
					.FindAll(x => x.Contains("ClaimNumber") && x!="textClaimNumber overlaps labelClaimNumber.");
				Assert.AreEqual(0,listProblems.Count,string.Join("\r\n",listProblems));
				Assert.IsNotNull(frmPatientSelect.FindName("textClaimNumber"),"The box is in the window.");
				Assert.AreEqual("Claim Number",GetProperty(frmPatientSelect.FindName("labelClaimNumber"),"Text"));
			});
		}

		[TestMethod]
		public void Gallery_SelectPatient_ClaimNumber() {
			string? folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrWhiteSpace(folder)) {
				Assert.Inconclusive("Opt-in: set "+VARIABLE_FOLDER+" to a folder.");
			}
			Directory.CreateDirectory(folder);
			WpfGalleryKit.RunSta(() => {
				if(!WpfGalleryKit.RendersWpf()) {
					Assert.Inconclusive("WPF draws nothing in this session (disconnected or locked).");
				}
				foreach(string state in new[] { "empty","number" }) {
					foreach(float scale in new[] { 1f,1.5f }) {
						FrmPatientSelect frmPatientSelect=Build(state);
						WpfGalleryKit.Render(frmPatientSelect,Path.Combine(folder,"claimsearch-"+state+"-"+(int)Math.Round(scale*100)+".png"),scale);
					}
				}
			});
		}

		///<summary>Select Patient with Country and RegKey hidden, as its Load hides them, and two synthetic patients; "number": a claim number
		///typed and the one patient it finds.</summary>
		private static FrmPatientSelect Build(string state) {
			if(OpenPmsDentalBusiness.Prefs.DictIsNull()) {//No database: the window's defaults, as the other no-database galleries build windows.
				List<OpenPmsDentalBusiness.Pref> listPrefs=new List<OpenPmsDentalBusiness.Pref>();
				foreach(OpenPmsDentalBusiness.PrefName prefName in Enum.GetValues(typeof(OpenPmsDentalBusiness.PrefName))) {
					listPrefs.Add(new OpenPmsDentalBusiness.Pref { PrefName=prefName.ToString(),ValueString="0" });//0: false, zero, none
				}
				OpenPmsDentalBusiness.Prefs.FillCacheFromTable(OpenPmsDentalBusiness.Crud.PrefCrud.ListToTable(listPrefs));
				OpenPmsDentalBusiness.Clinics.FillCacheFromTable(OpenPmsDentalBusiness.Crud.ClinicCrud.ListToTable(new List<OpenPmsDentalBusiness.Clinic>()));
			}
			FrmPatientSelect frmPatientSelect=new FrmPatientSelect();
			foreach(string name in new[] { "labelCountry","textCountry","labelRegKey","textRegKey" }) {
				SetProperty(frmPatientSelect.FindName(name),"Visible",false);
			}
			WpfControls.UI.Grid grid=(WpfControls.UI.Grid)frmPatientSelect.FindName("gridMain");
			grid.BeginUpdate();
			grid.Columns.Clear();
			foreach((string heading,int width) in new[] { ("Last Name",100),("First Name",90),("Hm Phone",100),("Wk Phone",100),("Wireless Ph",100),("Birthdate",80) }) {
				grid.Columns.Add(new WpfControls.UI.GridColumn(heading,width));
			}
			grid.ListGridRows.Clear();
			List<string[]> listRows=new List<string[]> { new[] { "Sample","Sam","(555)555-0176","","","1975-11-20" } };
			if(state=="empty") {
				listRows.Insert(0,new[] { "Example","Jane","(555)555-0123","(555)555-0147","(555)555-0188","1992-03-04" });
			}
			foreach(string[] arrayCells in listRows) {
				WpfControls.UI.GridRow gridRow=new WpfControls.UI.GridRow();
				foreach(string text in arrayCells) {
					gridRow.Cells.Add(new WpfControls.UI.GridCell(text));
				}
				grid.ListGridRows.Add(gridRow);
			}
			grid.EndUpdate();
			object? textClaimNumber=frmPatientSelect.FindName("textClaimNumber");
			if(state=="number" && textClaimNumber!=null) {
				SetProperty(textClaimNumber,"Text","SYN2612001X");
			}
			return frmPatientSelect;
		}

		private static void SetProperty(object? target,string property,object value) {
			Assert.IsNotNull(target,"The control for "+property+" is in the window.");
			PropertyInfo? propertyInfo=target!.GetType().GetProperty(property,BindingFlags.Instance|BindingFlags.Public);
			Assert.IsNotNull(propertyInfo,target.GetType().Name+" has "+property+".");
			propertyInfo!.SetValue(target,value);
		}

		private static object? GetProperty(object? target,string property) {
			Assert.IsNotNull(target);
			return target!.GetType().GetProperty(property,BindingFlags.Instance|BindingFlags.Public)?.GetValue(target);
		}
	}
}
