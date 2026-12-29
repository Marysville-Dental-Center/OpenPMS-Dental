// Fills claim forms from a list of cases and writes what the program's printout (FormClaimPrint) puts in each item of each page into a file, for comparison with another implementation of the same filler
// (docs/develop/testing.md, "The fillers' results"). Runs only when OPMS_CLAIM_FILL_CASES names the folder with claims.sql, forms.sql and cases.json, and OPMS_CLAIM_FILL_RESULTS the folder for the results.
// Synthetic patients only, in a scratch database of its own; nothing is printed and no window is shown.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using ForkMigrationTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MySqlConnector;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.ForkMigrations;

namespace M2CLAIMFORMTests {
	[TestClass]
	public class FillClaimCasesTests {
		private static readonly JsonSerializerOptions _jsonSerializerOptions=new JsonSerializerOptions { Encoder=JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

		public TestContext TestContext { get; set; }=null!;

		///<summary>One case: which claim on which form. The names are the ones of cases.json.</summary>
		private class FillCase {
			public string Case { get; set; }="";
			public long ClaimNum { get; set; }
			public long PatNum { get; set; }
			///<summary>The description of a form of forms.sql, or of one of the program's own. Null: the claim's, or else the plan's.</summary>
			public string? Form { get; set; }
			public Dictionary<string,string>? Preferences { get; set; }
			public string? Note { get; set; }
		}

		[TestMethod]
		public void WriteResultsOfTheClaimFormFiller() {
			string? folderCases=Environment.GetEnvironmentVariable("OPMS_CLAIM_FILL_CASES");
			string? folderResults=Environment.GetEnvironmentVariable("OPMS_CLAIM_FILL_RESULTS");
			if(string.IsNullOrEmpty(folderCases) || string.IsNullOrEmpty(folderResults)) {
				Assert.Inconclusive("OPMS_CLAIM_FILL_CASES and OPMS_CLAIM_FILL_RESULTS are not set.");
			}
			ClaimFormDb.Begin();//skipped without a database
			List<FillCase> listFillCases=JsonSerializer.Deserialize<List<FillCase>>(File.ReadAllText(Path.Combine(folderCases,"cases.json")),
				new JsonSerializerOptions { UnmappedMemberHandling=System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow })!;
			string sql=File.ReadAllText(Path.Combine(folderCases,"claims.sql"))+"\n"+File.ReadAllText(Path.Combine(folderCases,"forms.sql"));
			Directory.CreateDirectory(folderResults);
			CultureInfo cultureInfo=new CultureInfo("en-US",useUserOverride:false);//not what somebody set in Windows
			cultureInfo.DateTimeFormat.ShortDatePattern="MM/dd/yyyy";//as DateTimeOD.NormalizeApplicationShortDateFormat makes it
			CultureInfo cultureInfoBefore=CultureInfo.CurrentCulture;
			string dbName=TestDb.ScratchName("claimfill");
			List<string> listReport=new List<string>();
			try {
				TestDb.CreateFresh24_3(dbName);
				ForkMigrationRunner.Run();
				CultureInfo.CurrentCulture=cultureInfo;
				using(MySqlConnection connection=TestDb.OpenServer()) {
					TestDb.Exec(connection,"USE `"+dbName+"`");
					TestDb.Exec(connection,sql);
				}
				Cache.Refresh(InvalidType.AllLocal);
				Dictionary<string,string> dictBefore=TestDb.ChecksumAllTables(dbName);
				foreach(FillCase fillCase in listFillCases) {
					Dictionary<string,string> dictPreferences=fillCase.Preferences??new Dictionary<string,string>();
					Dictionary<string,string> dictPreferencesBefore=dictPreferences.Keys.ToDictionary(x => x,x => PrefC.GetString(Enum.Parse<PrefName>(x)));
					SetPreferences(dictPreferences);
					try {
						WriteCase(fillCase,Path.Combine(folderResults,fillCase.Case+".json"),listReport);
					}
					catch(Exception ex) when(!(ex is AssertFailedException)) {
						listReport.Add(fillCase.Case+"\terror\t"+ex.GetType().Name+": "+ex.Message+"\t"+(ex.StackTrace??"").Split('\n')[0].Trim());
					}
					SetPreferences(dictPreferencesBefore);
				}
				Dictionary<string,string> dictAfter=TestDb.ChecksumAllTables(dbName);
				listReport.AddRange(dictAfter.Keys.Where(x => !dictBefore.TryGetValue(x,out string? sum) || sum!=dictAfter[x]).Select(x => "\twrote\t"+x));
			}
			finally {
				CultureInfo.CurrentCulture=cultureInfoBefore;
				TestDb.Drop(dbName);
				ClaimFormDb.Begin();
				Cache.Refresh(InvalidType.AllLocal);
			}
			File.WriteAllLines(Path.Combine(folderResults,"report.tsv"),listReport);
			TestContext.WriteLine(string.Join("\r\n",listReport));
			Assert.IsFalse(listReport.Any(x => x.Contains("\terror\t") || x.Contains("\twrote\t")),string.Join("\r\n",listReport));
		}

		private static void SetPreferences(Dictionary<string,string> dictPreferences) {
			foreach(KeyValuePair<string,string> pair in dictPreferences) {
				Prefs.UpdateRaw(pair.Key,pair.Value);
			}
			if(dictPreferences.Count>0) {
				Cache.Refresh(InvalidType.Prefs);
			}
		}

		///<summary>One line for each item that prints a text, page by page; Item is its place in the form's list, from 0. The pictures of a form are left out.</summary>
		private static void WriteCase(FillCase fillCase,string path,List<string> listReport) {
			ClaimForm? claimForm=null;
			if(fillCase.Form!=null) {
				claimForm=(ClaimForms.GetFirstOrDefault(x => x.ClaimFormNum>=990000 && x.Description==fillCase.Form)??ClaimForms.GetInternalClaim(fillCase.Form))
					??throw new ApplicationException("There is no form "+fillCase.Form+".");
			}
			ClaimPrintHarness claimPrintHarness=new ClaimPrintHarness(claimForm,fillCase.ClaimNum,fillCase.PatNum);
			List<string[]> listPages=claimPrintHarness.FillAllPages();
			ClaimForm claimFormUsed=claimPrintHarness.ClaimFormUsed;
			string Json(object value) => JsonSerializer.Serialize(value,_jsonSerializerOptions);
			StringBuilder stringBuilder=new StringBuilder();
			stringBuilder.Append("{\n  \"Case\": "+Json(fillCase.Case)+",\n  \"Culture\": \"en-US\",\n  \"Form\": "+Json(claimFormUsed.Description)+",\n  \"LinesOnAPage\": "
				+claimPrintHarness.ProcLimit().ToString(CultureInfo.InvariantCulture)+",\n  \"Pages\": [\n");
			int count=0;
			for(int page=0;page<listPages.Count;page++) {
				List<string> listLines=new List<string>();
				for(int i=0;i<claimFormUsed.Items.Count;i++) {
					ClaimFormItem claimFormItem=claimFormUsed.Items[i];
					if(!string.IsNullOrEmpty(claimFormItem.ImageFileName)) {
						continue;
					}
					listLines.Add("      {\"Item\": "+i.ToString(CultureInfo.InvariantCulture)+", \"FieldName\": "+Json(claimFormItem.FieldName??"")+", \"FormatString\": "+Json(claimFormItem.FormatString??"")
						+", \"Text\": "+Json(listPages[page][i]??"")+"}");
				}
				count+=listLines.Count;
				stringBuilder.Append("    [\n"+string.Join(",\n",listLines)+"\n    ]"+(page<listPages.Count-1 ? "," : "")+"\n");
			}
			stringBuilder.Append("  ]\n}\n");
			File.WriteAllText(path,stringBuilder.ToString());
			listReport.Add(fillCase.Case+"\tfilled\t"+claimFormUsed.Description+"\t"+listPages.Count+"\t"+count);
		}
	}
}
