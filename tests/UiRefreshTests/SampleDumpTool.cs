// A dump of a synthetic test database for the window checks (tests/WindowChecksTests: OPMS_WINDOW_CHECKS_DUMP), made on any machine: a scratch
// database from db/init/new-database.sql with the window checks' patient #1 (the fictional Stage Gatetest) and the fictional practice of the
// how-to pictures (DocSampleData; user Admin with a blank password), written by MariaDB's mariadb-dump to the file OPMS_SAMPLE_DUMP names, then dropped. The window checks restore it into
// their own copy. Groups that expect the data of the older synthetic dump (group B's Gatetest patient) report what they miss; the checks
// written against this one (FB-4's, InProcChecks.FB4.cs) need only it. Opt-in: skipped unless OPMS_SAMPLE_DUMP is set. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class SampleDumpTool {
		public const string VARIABLE_FILE="OPMS_SAMPLE_DUMP";

		[TestMethod]
		public void SampleDump_Write() {
			string path=Environment.GetEnvironmentVariable(VARIABLE_FILE);
			if(string.IsNullOrEmpty(path)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FILE+" names the dump file to write.");
			}
			string skipReason=DocScreenshotDb.GetSkipReason();
			if(skipReason!=null) {
				Assert.Inconclusive(skipReason);
			}
			string folderBin=Path.Combine(Environment.GetEnvironmentVariable("ProgramW6432")??Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
				"MariaDB 10.11","bin");
			string pathDump=Path.Combine(folderBin,"mariadb-dump.exe");
			Assert.IsTrue(File.Exists(pathDump),"No "+pathDump);
			string dbName=DocScreenshotDb.NewName();
			bool isUnitTestBefore=ODBuild.IsUnitTest;
			try {
				StaRunner.Run(() => {
					ODBuild.IsUnitTest=true;
					Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");
					DocScreenshotDb.Create(dbName);
					//Patient #1 is the window checks' sign of their synthetic dump (ScratchDb): the fictional Stage Gatetest, before the practice.
					Patient patient=new Patient { LName="Gatetest",FName="Stage",PatStatus=PatientStatus.Patient,Birthdate=new DateTime(1980,1,1),
						Address="",City="",State="",Zip="",WirelessPhone="555-0100" };
					Patients.Insert(patient,false);
					Patient patientOld=patient.Copy();
					patient.Guarantor=patient.PatNum;
					Patients.Update(patient,patientOld);
					Assert.AreEqual(1L,patient.PatNum,"The scratch database's first patient is #1.");
					DocSampleData.Insert();
					//A new database asks Admin to choose a password at the first sign-in; the window checks sign in with the blank one, so the
					//synthetic copy's Admin is not asked (a scratch database only, never a practice's).
					DataCore.NonQ("UPDATE userod SET IsPasswordResetRequired=0 WHERE UserName='Admin'");
				},TimeSpan.FromMinutes(10));
				Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
				ProcessStartInfo processStartInfo=new ProcessStartInfo(pathDump,
					"--host="+DocScreenshotDb.Server+" --port=3306 --user="+DocScreenshotDb.User+" --skip-ssl --single-transaction --routines --result-file=\""
					+Path.GetFullPath(path)+"\" "+dbName)
				{
					UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,
				};
				using Process process=Process.Start(processStartInfo);
				string error=process.StandardError.ReadToEnd();
				Assert.IsTrue(process.WaitForExit(600000),"mariadb-dump did not finish within 10 minutes.");
				Assert.AreEqual(0,process.ExitCode,"mariadb-dump: "+error);
			}
			finally {
				ODBuild.IsUnitTest=isUnitTestBefore;
				try {
					DocScreenshotDb.Drop(dbName);
				}
				catch(Exception ex) when(ex is MySqlConnector.MySqlException || ex is InvalidOperationException) {
					Console.WriteLine("The scratch database "+dbName+" was not dropped: "+ex.Message);
				}
				DocScreenshotDb.RestoreNoDatabaseGuard();
			}
			Assert.IsTrue(new FileInfo(path).Length>100000,"The dump is too small.");
		}
	}
}
