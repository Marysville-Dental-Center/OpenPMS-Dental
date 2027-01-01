// READS-INS, piece 2 (docs/port-notes/READS-INS.md): what the older eligibility request of Edit Insurance Plan says of the patient, the subscriber and the providers is the same text whether it is read from
// the database or taken from the rows. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using static M2INSPLANTests.InsTestData;

namespace M2INSPLANTests {
	[TestClass]
	public class DciEligibilityValuesDbTests {
		[TestInitialize]
		public void TestInitialize() {
			InsPlanDb.Begin();
		}

		private static Provider NewProvider(string fName,string lName,string npi) {
			Provider provider=new Provider { Abbr=lName,FName=fName,LName=lName,NationalProvID=npi,IsHidden=true,Specialty=8 };
			Providers.Insert(provider);
			Providers.RefreshCache();
			return provider;
		}

		private static Patient Change(Patient patient,Action<Patient> action) {
			Patient patientOld=patient.Copy();
			action(patient);
			Patients.Update(patient,patientOld);
			return Patients.GetPat(patient.PatNum);
		}

		private static string ToText(DciEligibilityPerson? person) {
			return person==null ? "nobody" : person.FName+"|"+person.LName+"|"+person.Birthdate+"|"+person.IsFemale;
		}

		private static string ToText(DciEligibilityValues dciEligibilityValues) {
			return ToText(dciEligibilityValues.Patient)+" / "+ToText(dciEligibilityValues.Subscriber)+" / "+dciEligibilityValues.ProviderDefault+" / "+dciEligibilityValues.ProviderPrimary;
		}

		private static string FindRoot() {
			System.IO.DirectoryInfo? directoryInfo=new System.IO.DirectoryInfo(AppContext.BaseDirectory);
			while(directoryInfo!=null && !System.IO.File.Exists(System.IO.Path.Combine(directoryInfo.FullName,"LICENSE"))) {
				directoryInfo=directoryInfo.Parent;
			}
			return directoryInfo?.FullName??throw new InvalidOperationException("The repository's root was not found.");
		}

		private static string CheckSame(Patient patient,Patient? subscriber) {
			string text=ToText(DciEligibilityValues.ReadFromDb(patient.PatNum,subscriber?.PatNum??0));
			Assert.AreEqual(text,ToText(DciEligibilityValues.FromRows(patient,subscriber)));
			return text;
		}

		[TestMethod]
		public void SameText_FromTheDatabaseAndFromTheRows() {
			string provNumOld=PrefC.GetString(PrefName.PracticeDefaultProv);
			try {
				Provider providerDefault=NewProvider("Dora","D'Default & Co","1234567893");
				Provider providerPrimary=NewProvider("Paul","Primary","");
				Prefs.UpdateLong(PrefName.PracticeDefaultProv,providerDefault.ProvNum);
				Prefs.RefreshCache();
				long patNumGuarantor=NewPatient().PatNum;//whom the request does not name
				Patient subscriber=Change(NewPatient(),x => {
					x.FName="Sue";
					x.LName="O\"Subscriber <\\>";
					x.Birthdate=new DateTime(1979,1,2);
					x.Gender=PatientGender.Female;
					x.PriProv=providerDefault.ProvNum;
				});
				Patient patient=Change(NewPatient(),x => {
					x.FName=" Zoë";
					x.LName="Synthetic-Child";
					x.Birthdate=new DateTime(2015,12,31);
					x.Gender=PatientGender.Unknown;
					x.PriProv=providerPrimary.ProvNum;
					x.Guarantor=patNumGuarantor;
				});
				string text=CheckSame(patient,subscriber);
				StringAssert.Contains(text,"Synthetic-Child|12/31/2015|False / Sue|O\"Subscriber <\\>|01/02/1979|True / (Dora, D'Default & Co, 8, 1234567893) / (Paul, Primary)");
				DciEligibilityValues.ReadFromDb(patient.PatNum,subscriber.PatNum).CheckBirthdates(isOwnSubscriber:false);
				//No birth date is stored as the first day there is, and no request is made with it.
				StringAssert.Contains(CheckSame(Change(patient,x => x.Birthdate=DateTime.MinValue),subscriber),"Synthetic-Child|01/01/0001|");
				StringAssert.StartsWith(Assert.ThrowsExactly<CodeBase.ODException>(() => DciEligibilityValues.ReadFromDb(patient.PatNum,subscriber.PatNum).CheckBirthdates(isOwnSubscriber:false)).Message,
					"The patient has no birth date in the chart.");
				string source=System.IO.File.ReadAllText(System.IO.Path.Combine(FindRoot(),"OpenPmsDental","Forms","FormInsPlan.cs"));
				StringAssert.Contains(source,"dciEligibilityValues.CheckBirthdates(_patPlan.PatNum==_insSub.Subscriber);","The window asks before it sends.");
				//No primary provider, nobody as the subscriber, no default provider.
				Patient patientAlone=Change(Patients.GetPat(patient.PatNum),x => {
					x.PriProv=0;
					x.Guarantor=0;
				});
				Prefs.UpdateLong(PrefName.PracticeDefaultProv,0);
				Prefs.RefreshCache();
				StringAssert.EndsWith(CheckSame(patientAlone,null),"|False / nobody /  / ");
			}
			finally {
				Prefs.UpdateString(PrefName.PracticeDefaultProv,provNumOld);
				Prefs.RefreshCache();
			}
		}
	}
}
