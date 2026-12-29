// The two query windows (FormQuery, FormUserQuery) with the table of a raw report from the program's query and from the OpenPMS API, where there is no query (docs/port-notes/READS-REPORTS.md, group 4), at 100%
// and 150%, on DocScreenshots' fictional practice in a scratch database. Opt-in: OPMS_QUERYTABLE_GALLERY names the folder. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class QueryWindowTableGallery {
		private const string VARIABLE_FOLDER="OPMS_QUERYTABLE_GALLERY";
		private const string QUERY="SELECT PatNum,LName,FName,Birthdate,HmPhone,PriProv,PatStatus FROM patient ORDER BY LName,FName";

		[TestMethod]
		public void Gallery_QueryWindows_WithAndWithoutAQuery_At100And150() {
			string? folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the pictures.");
			}
			string? skipReason=DocScreenshotDb.GetSkipReason();
			if(skipReason!=null) {
				Assert.Inconclusive(skipReason);
			}
			Directory.CreateDirectory(folder);
			List<string> listFailed=new List<string>();
			List<string> listSaved=new List<string>();
			string dbName=DocScreenshotDb.NewName();
			bool isUnitTestBefore=ODBuild.IsUnitTest;
			CultureInfo cultureInfoDefaultBefore=CultureInfo.DefaultThreadCurrentCulture;
			CultureInfo cultureInfo=new CultureInfo("en-US",false);
			CultureInfo.DefaultThreadCurrentCulture=cultureInfo;
			try {
				StaRunner.Run(() => {
					ODBuild.IsUnitTest=true;
					Thread.CurrentThread.CurrentCulture=cultureInfo;
					Thread.CurrentThread.CurrentUICulture=cultureInfo;
					DocScreenshotDb.Create(dbName);
					DocSampleData.Insert();
					foreach(bool isTableGiven in new[] { false,true }) {
						foreach(bool isUserQuery in new[] { false,true }) {
							foreach(float scale in new[] { 1f,1.5f }) {
								FB3Gallery.Save(folder,(isTableGiven ? "after" : "before")+"-"+(isUserQuery ? "FormUserQuery" : "FormQuery")+"-"+(scale==1f ? "100" : "150"),listSaved,listFailed,
									() => FB3Gallery.DrawDialogAt(MakeWindow(isTableGiven,isUserQuery),scale,form => WaitForRows(form)));
							}
						}
					}
				},TimeSpan.FromMinutes(15));
			}
			finally {
				ODBuild.IsUnitTest=isUnitTestBefore;
				CultureInfo.DefaultThreadCurrentCulture=cultureInfoDefaultBefore;
				try {
					DocScreenshotDb.Drop(dbName);
				}
				catch(Exception ex) {
					listFailed.Add("The scratch database "+dbName+" was not dropped ("+ex.GetType().Name+"): drop docs_screens_* by hand.");
				}
				DocScreenshotDb.RestoreNoDatabaseGuard();
			}
			Assert.AreEqual("",string.Join("; ",listFailed));
			Assert.AreEqual(8,listSaved.Count);
		}

		///<summary>As the program opens them.</summary>
		private static FormODBase MakeWindow(bool isTableGiven,bool isUserQuery) {
			DataTable table=DataCore.GetTable(QUERY);
			Dictionary<long,string> dictNames=table.Rows.Cast<DataRow>().Select(x => PIn.Long(x["PatNum"].ToString())).Distinct().ToDictionary(x => x,x => Patients.GetNameLF(x));
			if(isUserQuery) {
				FormUserQuery formUserQuery=isTableGiven ? new FormUserQuery(table,dictNames) : new FormUserQuery(QUERY,submitQueryOnLoad:true);
				formUserQuery.textTitle.Text="Patients Raw Report";
				return formUserQuery;
			}
			FormQuery formQuery=isTableGiven ? new FormQuery(table,dictNames) : new FormQuery(new ReportSimpleGrid { Query=QUERY });
			formQuery.IsReport=false;
			formQuery.SubmitQuery();
			if(!isTableGiven) {
				formQuery.textQuery.Text=QUERY;
			}
			return formQuery;
		}

		///<summary>FormUserQuery runs its query on a thread of its own.</summary>
		private static void WaitForRows(FormODBase form) {
			if(form is FormUserQuery) {
				OpenPmsDental.UI.GridOD gridOD=(OpenPmsDental.UI.GridOD)typeof(FormUserQuery).GetField("_gridResults",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(form)!;
				Stopwatch stopwatch=Stopwatch.StartNew();
				while(gridOD.ListGridRows.Count==0 && stopwatch.ElapsedMilliseconds<15000) {
					Application.DoEvents();
				}
			}
			DocScreenshots.Settle();
		}
	}
}
