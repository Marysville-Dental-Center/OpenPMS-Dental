// MA-ROUTE-IMAGES, bug 73 (docs/specs/api-images-forms.md, section 9): the folder that the TigerView bridge watches: a file that cannot be filed stays in it and has a line in
// the log, without its name. On a scratch database and folders of its own. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental.Bridges;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.FileIO;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class TigerViewFolderDbTests {
		private readonly string _folder=Path.Combine(Path.GetTempPath(),"opms-tigerview-"+Guid.NewGuid().ToString("N"));
		private string _loggerDirWas="";
		private bool _isUnitTestWas;
		private string? _localAtoZWas;

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			_loggerDirWas=Logger.LoggerDirOverride;
			_isUnitTestWas=ODBuild.IsUnitTest;
			_localAtoZWas=FileAtoZ.LocalAtoZpath;
			Directory.CreateDirectory(Path.Combine(_folder,"Images"));
			Directory.CreateDirectory(Path.Combine(_folder,"Logs"));
			Directory.CreateDirectory(Path.Combine(_folder,"In"));
			Logger.CloseLogger();
			Logger.LoggerDirOverride=Path.Combine(_folder,"Logs");
			ODBuild.IsUnitTest=false;//the logger writes nothing in a unit test
			PrefT.UpdateInt(PrefName.AtoZfolderUsed,(int)DataStorageType.LocalAtoZ);
			FileAtoZ.LocalAtoZpath=Path.Combine(_folder,"Images");
		}

		[TestCleanup]
		public void TestCleanup() {
			if(ProcDb.SkipReason!=null) {
				return;
			}
			ApiRouting.FuncIsRoutedOverride=null;
			Logger.CloseLogger();
			Logger.LoggerDirOverride=_loggerDirWas;
			ODBuild.IsUnitTest=_isUnitTestWas;
			FileAtoZ.LocalAtoZpath=_localAtoZWas;
			PrefT.RevertPrefChanges();
			Directory.Delete(_folder,true);
		}

		///<summary>The file comes into the folder. Returns the lines of the log that it made.</summary>
		private string Arrive(string fileName) {
			string folderIn=Path.Combine(_folder,"In");
			File.WriteAllBytes(Path.Combine(folderIn,fileName),new byte[] { 1,2,3 });
			typeof(TigerView).GetMethod("OnCreated",BindingFlags.Static|BindingFlags.NonPublic)!.Invoke(null,
				new object?[] { null,new FileSystemEventArgs(WatcherChangeTypes.Created,folderIn,fileName) });
			Logger.CloseLogger();
			string[] arrayLogs=Directory.GetFiles(Path.Combine(_folder,"Logs"),"*",SearchOption.AllDirectories);
			string log=string.Join("",arrayLogs.Select(File.ReadAllText));
			Array.ForEach(arrayLogs,File.Delete);
			return log;
		}

		private bool IsInFolder(string fileName) {
			return File.Exists(Path.Combine(_folder,"In",fileName));
		}

		[TestMethod]
		public void AFileThatCannotBeFiled_StaysAndHasOneLine_WithoutItsName() {
			foreach((string fileName,string reason) in new[] { ("tmbNone.tig","its name does not have four parts"),("tmb.20260102.NOBODY9.tig","no patient has the number in its name") }) {
				string log=Arrive(fileName);
				Assert.AreEqual(1,log.Split('\n',StringSplitOptions.RemoveEmptyEntries).Length,log);
				StringAssert.Contains(log,reason);
				StringAssert.Contains(log," in the folder)");
				Assert.IsFalse(log.Contains("tmb") || log.Contains("NOBODY9") || log.Contains(_folder),log);
				Assert.IsTrue(IsInFolder(fileName));
			}
		}

		///<summary>An image was filed in a chart that is deleted, where nobody sees it.</summary>
		[TestMethod]
		public void AFileOfADeletedChart_StaysInTheFolder() {
			Patient patient=PatientT.CreatePatient(suffix:"Tiger",lName:"Sample",fName:"Gone");
			Patient patientOld=patient.Copy();
			patient.PatStatus=PatientStatus.Deleted;
			Patients.Update(patient,patientOld);
			string fileName="tmb.20260102."+patient.PatNum+".tig";
			StringAssert.Contains(Arrive(fileName),"no patient has the number in its name");
			Assert.IsTrue(IsInFolder(fileName));
		}

		///<summary>The image category "Xray" is made when there is none. Through the API that can be refused, or the API is away: the file waits in the folder.</summary>
		[TestMethod]
		public void WhenTheCategoryCannotBeMade_TheFileStays_ThenItIsFiled() {
			Assert.IsFalse(Defs.GetDefsForCategory(DefCat.ImageCats).Any(x => x.ItemName.ToLower()=="xray"),"The scratch database has none.");
			Patient patient=PatientT.CreatePatient(suffix:"Tiger",lName:"Sample",fName:"Jane");
			Patient patientOld=patient.Copy();
			patient.ChartNumber="SAMPLE7X";
			Patients.Update(patient,patientOld);
			const string FILE="tmb.20260102.SAMPLE7X.tig";
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.SetupLists;
			string log=Arrive(FILE);
			ApiRouting.FuncIsRoutedOverride=null;
			StringAssert.Contains(log,"A file could not be filed (file 1 of 1 in the folder): ");
			Assert.IsFalse(log.Contains("SAMPLE7X") || log.Contains("Jane") || log.Contains(_folder),log);
			Assert.IsTrue(IsInFolder(FILE));
			Assert.AreEqual(0,Documents.GetAllWithPat(patient.PatNum).Length);
			try {
				Assert.AreEqual("",Arrive(FILE));
				Assert.IsFalse(IsInFolder(FILE));
				Assert.AreEqual(1,Documents.GetAllWithPat(patient.PatNum).Length);
			}
			finally {
				Defs.GetDefsForCategory(DefCat.ImageCats).Where(x => x.ItemName=="Xray").ToList().ForEach(x => DefT.DeleteOne(x.DefNum));
			}
		}
	}
}
