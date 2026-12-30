// BUGS-PATIENTS (docs/specs/api-patients.md, section 9, bug 42): the files Paperless Technology writes are deleted only after everything in them was saved;
// else they are kept under another name and staff are told. A folder of the test's own; no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental.Bridges;
using OpenPmsDentalBusiness;

namespace BPROCTests {
	[TestClass]
	public class PaperlessImportFilesTests {
		private static readonly DateTime _dateTimeNow=new DateTime(2026,12,23,9,30,5);
		private string _folder="";
		private string[] _arrayPaths=Array.Empty<string>();
		private readonly List<string> _listShown=new List<string>();

		[TestInitialize]
		public void TestInitialize() {
			_folder=Path.Combine(Path.GetTempPath(),"opms_paperless_"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(_folder);
			_arrayPaths=new[] { Path.Combine(_folder,"patientinfo_PT.csv"),Path.Combine(_folder,"patientmedalerts.csv") };
			foreach(string path in _arrayPaths) {
				File.WriteAllText(path,"synthetic");
			}
		}

		[TestCleanup]
		public void TestCleanup() {
			Directory.Delete(_folder,recursive:true);
		}

		private string[] GetNames() {
			return Directory.GetFiles(_folder).Select(x => Path.GetFileName(x)).OrderBy(x => x,StringComparer.Ordinal).ToArray();
		}

		///<summary>Bug 46: the bridge's own form of a date was not read, so that every import erased the birth date, and a mask did too.</summary>
		[TestMethod]
		[DataRow("19800210","1980-02-10",false)]
		[DataRow("02/10/1980","1980-02-10",false)]
		[DataRow("","1975-06-05",false)]
		[DataRow("xx/xx/xxxx","1975-06-05",false)]
		[DataRow("XX/XX/1980","1975-06-05",false)]
		[DataRow("19801345","1975-06-05",true)]
		[DataRow("spring","1975-06-05",true)]
		public void ABirthdate_IsRead_OrLeavesTheStoredOne(string text,string expected,bool isUnreadableExpected) {
			DateTime birthdate=PaperlessTechnology.ReadBirthdate(text,new DateTime(1975,6,5),out bool isUnreadable);
			Assert.AreEqual(expected+" "+isUnreadableExpected,birthdate.ToString("yyyy-MM-dd")+" "+isUnreadable);
		}

		///<summary>Through the OpenPMS API the patient comes without what the user may not see: reading it stopped every import of such a user.</summary>
		[TestMethod]
		public void WhatTheUserMayNotSee_IsLeftAsItIs_AndTheRestIsImported() {
			Patient patient=new Patient { PatNum=5,SSN="xxxxx1234" };
			typeof(TableBase).GetMethod("SetColumnsNotKnown",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!
				.Invoke(patient,new object[] { new[] { nameof(Patient.Birthdate),nameof(Patient.SSN) } });
			Assert.IsTrue(!patient.IsBirthdateTold && patient.IsSsnMasked);
			string note=PaperlessTechnology.TakeBirthdateAndSsn(patient,"19800210","000451234");
			Assert.IsTrue(!patient.IsBirthdateTold && patient.IsSsnMasked,"Neither is replaced.");
			StringAssert.Contains(note,"Birth date: not compared");
			StringAssert.Contains(note,"Social Security number: not compared");
			Assert.IsFalse(note.Contains("1980") || note.Contains("1234"),"The commlog names neither.");
			Assert.AreEqual("",PaperlessTechnology.TakeBirthdateAndSsn(patient,"xx/xx/xxxx",""));
			Patient patientTold=new Patient { PatNum=6,SSN="" };
			Assert.AreEqual("Birth date (not imported): spring\r\n",PaperlessTechnology.TakeBirthdateAndSsn(patientTold,"spring",""));
			Assert.AreEqual("",PaperlessTechnology.TakeBirthdateAndSsn(patientTold,"19800210",""));
			Assert.AreEqual(new DateTime(1980,2,10),patientTold.Birthdate);
		}

		///<summary>Bug 47: a woman was made a man.</summary>
		[TestMethod]
		[DataRow("F",PatientGender.Female)]
		[DataRow("M",PatientGender.Male)]
		[DataRow("",PatientGender.Unknown)]
		public void AGender_IsTheOneInTheFile(string text,PatientGender expected) {
			Assert.AreEqual(expected,PaperlessTechnology.ReadGender(text,PatientGender.Unknown));
		}

		[TestMethod]
		public void Imported_TheFilesAreThereUntilItIsSaved_ThenDeleted() {
			bool areThere=false;
			PaperlessImportFiles.Import(_arrayPaths,() => {
				areThere=_arrayPaths.All(x => File.Exists(x));
				return true;
			},_dateTimeNow,_listShown.Add);
			Assert.IsTrue(areThere,"Deleted before the save, a save that failed lost what the patient filled in.");
			Assert.AreEqual(0,GetNames().Length);
			Assert.AreEqual(0,_listShown.Count);
		}

		[TestMethod]
		public void NotImported_OrStoppedByAnError_BothFilesAreKeptByAnotherName_AndStaffAreTold() {
			foreach(Func<bool> funcImport in new Func<bool>[] { () => false,() => throw new InvalidOperationException("Synthetic value of a patient") }) {
				TestCleanup();
				TestInitialize();
				_listShown.Clear();
				PaperlessImportFiles.Import(_arrayPaths,funcImport,_dateTimeNow,_listShown.Add);//an exception on the watcher's thread would end the program
				CollectionAssert.AreEqual(new[] { "patientinfo_PT_not_imported_20261223_093005.csv","patientmedalerts_not_imported_20261223_093005.csv" },GetNames());
				Assert.AreEqual(1,_listShown.Count);
				StringAssert.Contains(_listShown[0],"patientinfo_PT_not_imported_20261223_093005.csv");
				Assert.IsFalse(_listShown[0].Contains("Synthetic value"),"An unexpected error's message can quote values.");
			}
		}

		[TestMethod]
		public void Keep_OnlyWhatIsThere() {
			File.Delete(_arrayPaths[1]);
			Assert.AreEqual(1,PaperlessImportFiles.Keep(_arrayPaths,_dateTimeNow).Count);
			Assert.AreEqual(1,GetNames().Length);
		}
	}
}
