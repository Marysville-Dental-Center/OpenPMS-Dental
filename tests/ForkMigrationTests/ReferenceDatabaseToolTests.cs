// The Open Dental 25.3.48 reference database as tools/New-OdReferenceDatabase.ps1 loads it, with the patient portal's column and key.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Diagnostics;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MySqlConnector;
using OpenPmsDentalBusiness.ForkMigrations;

namespace ForkMigrationTests {
	[TestClass]
	public class ReferenceDatabaseToolTests {
		///<summary>Without them the tests of the adoption (SyntheticData, AdoptionValidation) are red on a database that the tool made. The tool reads the definition out of SchemaVerifier.cs:
		///this also says when it can't any more.</summary>
		[TestMethod]
		public void Reference25_3_48_HasThePortalsColumnAndKey_AsTheVerifierDefinesThem() {
			string skipReason=TestDb.GetSkipReason();
			if(skipReason!=null) {
				Assert.Inconclusive(skipReason);
			}
			//The tool takes only names like this one.
			string name="od_"+DateTime.UtcNow.ToString("yyMMddHHmmss")+Environment.ProcessId+"_schema";
			try {
				string output=RunTool("-Version","25.3.48","-Name",name);
				StringAssert.Contains(output,"422 tables");
				string ddl;
				using(MySqlConnection connection=TestDb.OpenServer())
				using(MySqlCommand command=new MySqlCommand("SHOW CREATE TABLE `"+name+"`.patient",connection))
				using(MySqlDataReader reader=command.ExecuteReader()) {
					Assert.IsTrue(reader.Read());
					ddl=reader.GetString(1);
				}
				StringAssert.Contains(ddl,"`"+SchemaVerifier.PortalActiveEmailColumn+"` "+SchemaVerifier.PortalActiveEmailColumnDefinitionBeforeStep);
				StringAssert.Contains(ddl,"UNIQUE KEY `"+SchemaVerifier.PortalActiveEmailIndex+"` (`"+SchemaVerifier.PortalActiveEmailColumn+"`)");
			}
			finally {
				using(MySqlConnection connection=TestDb.OpenServer())
				using(MySqlCommand command=new MySqlCommand("DROP DATABASE IF EXISTS `"+name+"`",connection)) {
					command.ExecuteNonQuery();
				}
			}
		}

		private static string RunTool(params string[] arrayArgs) {
			ProcessStartInfo processStartInfo=new ProcessStartInfo("powershell.exe") { RedirectStandardOutput=true,RedirectStandardError=true,UseShellExecute=false,CreateNoWindow=true };
			foreach(string arg in new[] { "-NoProfile","-ExecutionPolicy","Bypass","-File",TestDb.FindRepoFile(@"tools\New-OdReferenceDatabase.ps1") }.Concat(arrayArgs)) {
				processStartInfo.ArgumentList.Add(arg);
			}
			using(Process process=Process.Start(processStartInfo)) {
				System.Threading.Tasks.Task<string> taskError=process.StandardError.ReadToEndAsync();
				string output=process.StandardOutput.ReadToEnd();
				process.WaitForExit();
				Assert.AreEqual(0,process.ExitCode,output+taskError.Result);
				return output;
			}
		}
	}
}
