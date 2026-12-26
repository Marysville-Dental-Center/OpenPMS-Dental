// The message to a vaccine registry (HL7 VXU, guide release 1.4) says of each vaccine what became of it: given, given in part, refused with the reason, or not given. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.HL7;
using UnitTestsCore;

namespace FB2Tests {
	[TestClass]
	public class VaccineMessageTests {
		private const string CVX_CODE="9971";

		private static void Run(Action<Patient,long> action) {
			StaRunner.Run(() => {
				Fb2Db.Begin();
				Fb2Db.LogInWith(EnumPermType.EhrMeasureEventEdit);
				Prefs.UpdateString(PrefName.PracticeCity,"Salem");
				Prefs.UpdateString(PrefName.PracticeST,"OR");
				Prefs.UpdateBool(PrefName.EasyNoClinics,true);
				Prefs.RefreshCache();
				if(!Cvxs.CodeExists(CVX_CODE)) {
					Cvxs.Insert(new Cvx { CvxCode=CVX_CODE,Description="Example vaccine",IsActive="1" });
				}
				Patient patient=PatientT.CreatePatient(lName:"Sampleton",fName:"Registry",birthDate:new DateTime(2016,2,3));
				action(patient,VaccineDefs.Insert(new VaccineDef { CVXCode=CVX_CODE,VaccineName="Example vaccine" }));
			});
		}

		private static VaccinePat NewVaccine(Patient patient,long vaccineDefNum,VaccineCompletionStatus vaccineCompletionStatus) {
			VaccinePat vaccinePat=new VaccinePat { PatNum=patient.PatNum,VaccineDefNum=vaccineDefNum,DateTimeStart=new DateTime(2025,3,4,9,0,0),DateTimeEnd=new DateTime(2025,3,4,9,0,0),LotNumber="",Note="",
				FilledCity="Salem",FilledST="OR",AdministrationRoute=VaccineAdministrationRoute.Intramuscular,CompletionStatus=vaccineCompletionStatus };
			vaccinePat.VaccinePatNum=VaccinePats.Insert(vaccinePat);
			return vaccinePat;
		}

		///<summary>The fields of a segment of the message, by their numbers; null without the segment.</summary>
		private static string[]? GetFields(Patient patient,VaccinePat vaccinePat,string segment) {
			string message=new EhrVXU(patient,new List<VaccinePat> { vaccinePat }).GenerateMessage();
			string? line=message.Split(new[] { '\r','\n' },StringSplitOptions.RemoveEmptyEntries).SingleOrDefault(x => x.StartsWith(segment+"|",StringComparison.Ordinal));
			return line==null ? null : line.Split('|').Concat(Enumerable.Repeat("",30)).ToArray();
		}

		[TestMethod]
		[Timeout(180000)]
		public void ARefusedVaccine_IsSentWithItsReason_AndWithoutALot() {
			Run((patient,vaccineDefNum) => {
				foreach((VaccineRefusalReason vaccineRefusalReason,string expected) in new[] { (VaccineRefusalReason.ParentalDecision,"00^Parental decision^NIP002"),
					(VaccineRefusalReason.ReligiousExemption,"01^Religious exemption^NIP002"),(VaccineRefusalReason.Other,"02^Synthetic: ill today^NIP002"),(VaccineRefusalReason.PatientDecision,"03^Patient decision^NIP002") })
				{
					VaccinePat vaccinePat=NewVaccine(patient,vaccineDefNum,VaccineCompletionStatus.Refused);
					vaccinePat.RefusalReason=vaccineRefusalReason;
					vaccinePat.AdministeredAmt=1;
					vaccinePat.Note="Synthetic: ill today";
					Assert.AreEqual("",EhrVXU.Validate(patient,new List<VaccinePat> { vaccinePat }),"nothing was given, so there is no lot number to ask for");
					vaccinePat.LotNumber="A23E1";//typed before the patient refused
					string[] arrayFields=GetFields(patient,vaccinePat,"RXA")!;
					Assert.AreEqual(CVX_CODE+"^Example vaccine^CVX",arrayFields[5],"which vaccine was refused");
					CollectionAssert.AreEqual(new[] { "999","","","" },new[] { arrayFields[6],arrayFields[9],arrayFields[15],arrayFields[16] });
					Assert.AreEqual(expected,arrayFields[18]);
					Assert.AreEqual("RE",arrayFields[20]);
					StringAssert.StartsWith(GetFields(patient,vaccinePat,"ORC")![3],"9999^");
					Assert.IsNull(GetFields(patient,vaccinePat,"RXR"),"no route");
				}
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void ARefusalForAnotherReason_AsksForTheReason() {
			Run((patient,vaccineDefNum) => {
				VaccinePat vaccinePat=NewVaccine(patient,vaccineDefNum,VaccineCompletionStatus.Refused);
				StringAssert.Contains(EhrVXU.Validate(patient,new List<VaccinePat> { vaccinePat }),"Missing refusal reason.");
				vaccinePat.RefusalReason=VaccineRefusalReason.Other;
				StringAssert.Contains(EhrVXU.Validate(patient,new List<VaccinePat> { vaccinePat }),"Please enter the reason in the note.");
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void AVaccineThatWasNotGiven_HasNoAmount() {
			Run((patient,vaccineDefNum) => {
				VaccinePat vaccinePat=NewVaccine(patient,0,VaccineCompletionStatus.NotAdministered);
				vaccinePat.AdministeredAmt=1;
				string[] arrayFields=GetFields(patient,vaccinePat,"RXA")!;
				CollectionAssert.AreEqual(new[] { "998^no vaccine administered^CVX","999","","NA" },new[] { arrayFields[5],arrayFields[6],arrayFields[18],arrayFields[20] });
				StringAssert.StartsWith(GetFields(patient,vaccinePat,"ORC")![3],"9999^");
				Assert.IsNull(GetFields(patient,vaccinePat,"RXR"));
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void AVaccineThatWasGiven_OrGivenInPart_KeepsItsLotAndRoute() {
			Run((patient,vaccineDefNum) => {
				foreach((VaccineCompletionStatus vaccineCompletionStatus,string expected) in new[] { (VaccineCompletionStatus.Complete,"CP"),(VaccineCompletionStatus.PartiallyAdministered,"PA") }) {
					VaccinePat vaccinePat=NewVaccine(patient,vaccineDefNum,vaccineCompletionStatus);
					StringAssert.Contains(EhrVXU.Validate(patient,new List<VaccinePat> { vaccinePat }),"Missing lot number.");
					vaccinePat.LotNumber="A23E1";
					vaccinePat.DateExpire=new DateTime(2027,1,31);
					string[] arrayFields=GetFields(patient,vaccinePat,"RXA")!;
					CollectionAssert.AreEqual(new[] { "00^New immunization record^NIP001","A23E1","20270131","",expected },
						new[] { arrayFields[9],arrayFields[15],arrayFields[16],arrayFields[18],arrayFields[20] });
					StringAssert.StartsWith(GetFields(patient,vaccinePat,"ORC")![3],vaccinePat.VaccinePatNum+"^");
					Assert.IsNotNull(GetFields(patient,vaccinePat,"RXR"));
				}
			});
		}
	}
}
