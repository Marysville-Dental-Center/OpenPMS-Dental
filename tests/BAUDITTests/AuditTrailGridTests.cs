// The Audit Trail's grid without the window or a database (SECLOGHASH, docs/specs/remove-security-log-hash.md): every row has the grid's default
// text colour, and the columns and texts are those FormAudit.FillGrid wrote before. Synthetic entries only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;

namespace BAUDITTests {
	[TestClass]
	public class AuditTrailGridTests {
		[TestInitialize]
		public void TestInitialize() {
			//en-US: Lans.g returns the text without looking for a translation (no database is needed), and the dates read as below.
			Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");
			Thread.CurrentThread.CurrentUICulture=new CultureInfo("en-US");
		}

		private static SecurityLog MakeLog(EnumPermType permType,string logText,LogSources logSource=LogSources.None) {
			return new SecurityLog {
				SecurityLogNum=1,
				PermType=permType,
				UserNum=1,
				LogDateTime=new DateTime(2026,11,20,9,5,0),
				LogText=logText,
				PatNum=12,
				PatientName="12-Synthetic, Pat",
				CompName="WORKSTATION1",
				LogSource=logSource,
				DateTPrevious=DateTime.MinValue,
			};
		}

		private static string[] Texts(GridRow row) {
			return Enumerable.Range(0,row.Cells.Count).Select(i => row.Cells[i].Text).ToArray();
		}

		[TestMethod]
		public void GetColumns_TheNineColumnsOfTheAuditTrail() {
			List<GridColumn> listGridColumns=AuditTrailGrid.GetColumns("TableAudit");
			CollectionAssert.AreEqual(new[] { "Date","Time","Patient","User","Permission","Computer","Log Text","Log Source","Last Edit" },
				listGridColumns.Select(x => x.Heading).ToArray());
			CollectionAssert.AreEqual(new[] { 70,60,100,70,190,70,279,140,100 },listGridColumns.Select(x => x.ColWidth).ToArray());
			Assert.AreEqual(GridSortingStrategy.DateParse,listGridColumns[0].SortingStrategy);
			Assert.AreEqual(GridSortingStrategy.DateParse,listGridColumns[1].SortingStrategy);
		}

		///<summary>PARITY-WEB: what a double click opens. Values that the entry lacks are left out; a query is whole.</summary>
		[TestMethod]
		public void GetEntryText_AllValues_AndTheWholeText() {
			SecurityLog securityLog=MakeLog(EnumPermType.ChartModule,"Synthetic line 1\r\nline 2",LogSources.FHIR);
			securityLog.DateTPrevious=new DateTime(2026,11,19,8,0,0);
			Assert.AreEqual("Date: 11/20/2026\r\nTime: 9:05 AM\r\nPatient: 12-Synthetic, Pat\r\nUser: synthuser\r\nPermission: ChartModuleViewed\r\nComputer: WORKSTATION1\r\nLog Source: FHIR\r\n"
				+"Last Edit: 11/19/2026 8:00:00 AM\r\n\r\nSynthetic line 1\r\nline 2",AuditTrailGrid.GetEntryText("TableAudit",AuditTrails.FromLog(securityLog),"synthuser").Replace('\u202f',' '));
			string query="SELECT "+new string('1',1000);
			string text=AuditTrailGrid.GetEntryText("TableAudit",AuditTrails.FromLog(MakeLog(EnumPermType.UserQuery,query)),"synthuser");
			StringAssert.EndsWith(text,"\r\n\r\n"+query);
			Assert.IsFalse(text.Contains("Log Source") || text.Contains("Last Edit"),text);
		}

		[TestMethod]
		public void MakeRow_EveryEntryInTheDefaultColour() {
			//Entries the program wrote before SECLOGHASH (with a hash row), after it, by the OpenPMS API, or changed outside the program: the row
			//has nothing that tells them apart, and none is red.
			foreach(SecurityLog securityLog in new[] { MakeLog(EnumPermType.Setup,"Synthetic setup change"),MakeLog(EnumPermType.PatientEdit,"Edited",LogSources.FHIR),
				MakeLog(EnumPermType.UserQuery,"SELECT 1"),MakeLog(EnumPermType.ChartModule,"") })
			{
				GridRow row=AuditTrailGrid.MakeRow(AuditTrails.FromLog(securityLog),"synthuser");
				Assert.AreEqual(Color.Black,row.ColorText,securityLog.PermType.ToString());
				Assert.AreEqual(new GridRow().ColorText,row.ColorText,"The grid's default text colour.");
				Assert.IsNull(row.Tag,"The window adds the User Query's double click.");
			}
		}

		[TestMethod]
		public void MakeRow_TheTextsOfTheAuditTrail() {
			SecurityLog securityLog=MakeLog(EnumPermType.Setup,"Synthetic setup change");
			Assert.AreEqual("11/20/2026",securityLog.LogDateTime.ToShortDateString());
			//The time as the culture writes it (the space before AM depends on the runtime's culture data).
			CollectionAssert.AreEqual(new[] { "11/20/2026",securityLog.LogDateTime.ToShortTimeString(),"12-Synthetic, Pat","synthuser","Setup","WORKSTATION1","Synthetic setup change","","" },
				Texts(AuditTrailGrid.MakeRow(AuditTrails.FromLog(securityLog),"synthuser")),"None as the source and no previous date are blank.");
			securityLog.LogSource=LogSources.FHIR;
			securityLog.DateTPrevious=new DateTime(2026,11,19,16,30,15);
			string[] arrayTexts=Texts(AuditTrailGrid.MakeRow(AuditTrails.FromLog(securityLog),"synthuser"));
			Assert.AreEqual("FHIR",arrayTexts[7]);
			Assert.AreEqual(new DateTime(2026,11,19,16,30,15).ToString(),arrayTexts[8]);
			securityLog.DateTPrevious=new DateTime(1870,1,1);
			Assert.AreEqual("",Texts(AuditTrailGrid.MakeRow(AuditTrails.FromLog(securityLog),"synthuser"))[8],"Before 1880 is no date.");
		}

		[TestMethod]
		public void MakeRow_ModulePermissions_ShowTheirViews() {
			Dictionary<EnumPermType,string> dictExpected=new Dictionary<EnumPermType,string> {
				{ EnumPermType.ChartModule,"ChartModuleViewed" },
				{ EnumPermType.FamilyModule,"FamilyModuleViewed" },
				{ EnumPermType.AccountModule,"AccountModuleViewed" },
				{ EnumPermType.ImagingModule,"ImagesModuleViewed" },
				{ EnumPermType.TPModule,"TreatmentPlanModuleViewed" },
				{ EnumPermType.AppointmentCreate,"AppointmentCreate" },
			};
			foreach(KeyValuePair<EnumPermType,string> pair in dictExpected) {
				Assert.AreEqual(pair.Value,Texts(AuditTrailGrid.MakeRow(AuditTrails.FromLog(MakeLog(pair.Key,"")),"u"))[4],pair.Key.ToString());
			}
		}

		[TestMethod]
		public void MakeRow_UserQuery_IsCutTo200Characters() {
			string query="SELECT "+new string('x',300);
			string text=Texts(AuditTrailGrid.MakeRow(AuditTrails.FromLog(MakeLog(EnumPermType.UserQuery,query)),"u"))[6];
			Assert.AreEqual(CodeBase.StringTools.Truncate(query,AuditTrailGrid.USER_QUERY_CHARS,hasElipsis:true),text);
			Assert.IsTrue(text.Length<query.Length);
			string queryShort="SELECT 1";
			Assert.AreEqual(queryShort,Texts(AuditTrailGrid.MakeRow(AuditTrails.FromLog(MakeLog(EnumPermType.UserQuery,queryShort)),"u"))[6]);
			string other=new string('y',300);
			Assert.AreEqual(other,Texts(AuditTrailGrid.MakeRow(AuditTrails.FromLog(MakeLog(EnumPermType.Setup,other)),"u"))[6],"Only a User Query is cut.");
		}
	}
}
