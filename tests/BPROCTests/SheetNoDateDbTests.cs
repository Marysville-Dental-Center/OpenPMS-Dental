// No day, or one before 1880, writes nothing on a sheet, a letter or a label, and neither do the word and the time that belong to it: no "01/01/0001", no "12:00 AM", no "BD: " alone. The OpenPMS API does the same.
// A scratch database, synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class SheetNoDateDbTests {
		private Patient _patient=new Patient();

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			_patient=PatientT.CreatePatient(lName:"Sample",fName:"Jane");
			SetBirthdate(DateTime.MinValue);
		}

		private void SetBirthdate(DateTime birthdate) {
			Patient patientOld=Patients.GetPat(_patient.PatNum);
			_patient.Birthdate=birthdate;
			Patients.Update(_patient,patientOld);
		}

		///<summary>The fields, filled, by name; fixed texts as they are.</summary>
		private Dictionary<string,string> Fill(SheetTypeEnum sheetType,(string name,object value)[] arrayParameters,params string[] arrayFields) {
			SheetDef sheetDef=new SheetDef(sheetType) { SheetType=sheetType,Description="Synthetic",FontName="Arial",FontSize=9,Width=850,Height=1100,Parameters=SheetParameter.GetForType(sheetType),
				SheetFieldDefs=arrayFields.Select((x,i) => new SheetFieldDef { FieldType=x.Contains("[") ? SheetFieldType.StaticText : SheetFieldType.OutputText,FieldName=x.Contains("[") ? "" : x,FieldValue=x.Contains("[") ? x : "",
					XPos=20,YPos=20+i*20,Width=400,Height=15,FontName="Arial",FontSize=9f }).ToList() };
			Sheet sheet=SheetUtil.CreateSheet(sheetDef,_patient.PatNum);
			arrayParameters.ToList().ForEach(x => SheetParameter.SetParameter(sheet,x.name,x.value));
			SheetFiller.FillFields(sheet);
			return sheet.SheetFields.Select((x,i) => (key:arrayFields[i],x.FieldValue)).ToDictionary(x => x.key,x => x.FieldValue);
		}

		private static void AssertNothing(Dictionary<string,string> dictValues) {
			foreach(KeyValuePair<string,string> keyValuePair in dictValues) {
				Assert.AreEqual("",keyValuePair.Value.Trim(),keyValuePair.Key);
			}
		}

		[TestMethod]
		public void ABirthDate_ThatIsNotKnown() {
			AssertNothing(Fill(SheetTypeEnum.LabelPatient,new[] { ("PatNum",(object)_patient.PatNum) },"birthdate"));
			Dictionary<string,string> dictLetter=Fill(SheetTypeEnum.PatientLetter,new[] { ("PatNum",(object)_patient.PatNum) },"Born: [Birthdate].","Last: [dateLastAppt], [dateTimeLastAppt].","Plan: [dateOfLastSavedTP].");
			Assert.AreEqual("Born: .|Last: , .|Plan: .",string.Join("|",dictLetter.Values));
			SetBirthdate(new DateTime(1980,5,4));
			Assert.AreEqual("BD: 5/4/1980",Fill(SheetTypeEnum.LabelPatient,new[] { ("PatNum",(object)_patient.PatNum) },"birthdate")["birthdate"].Replace("05/04","5/4"));
		}

		[TestMethod]
		public void APrescription_WithoutADay() {
			RxPat rxPat=new RxPat { PatNum=_patient.PatNum,ProvNum=Providers.GetFirst().ProvNum,Drug="Synthetic 500 mg tab",Sig="Once a day",Disp="20",Refills="0" };
			RxPats.Insert(rxPat);
			AssertNothing(Fill(SheetTypeEnum.Rx,new[] { ("RxNum",(object)rxPat.RxNum) },"RxDate","RxDateMonthSpelled","pat.Birthdate"));
			AssertNothing(Fill(SheetTypeEnum.RxInstruction,new[] { ("RxNum",(object)rxPat.RxNum) },"rx.RxDate","rx.RxDateMonthSpelled","patient.Birthdate"));
		}

		///<summary>An appointment that is not scheduled yet: no day of the week and no midnight either. A routing slip still says what was not done.</summary>
		[TestMethod]
		public void AnAppointment_WithoutADay() {
			Appointment appointment=AppointmentT.CreateAppointment(_patient.PatNum,DateTime.Now,0,Providers.GetFirst().ProvNum);
			Appointment appointmentOld=appointment.Copy();
			appointment.AptDateTime=DateTime.MinValue;
			appointment.AptStatus=ApptStatus.UnschedList;
			Appointments.Update(appointment,appointmentOld);
			LabCase labCase=new LabCase { PatNum=_patient.PatNum,AptNum=appointment.AptNum,ProvNum=Providers.GetFirst().ProvNum,Instructions="" };
			LabCases.Insert(labCase);
			AssertNothing(Fill(SheetTypeEnum.LabelAppointment,new[] { ("AptNum",(object)appointment.AptNum) },"weekdayDateTime"));
			Dictionary<string,string> dictSlip=Fill(SheetTypeEnum.RoutingSlip,new[] { ("AptNum",(object)appointment.AptNum) },"appt.timeDate","dateLabSent","dateLabReceived");
			Assert.AreEqual("|Not Sent|Not Received",string.Join("|",dictSlip.Values));
		}

		///<summary>It raised a NullReferenceException: a lab case can be without a provider.</summary>
		[TestMethod]
		public void ALabCase_WithoutADay_AndWithoutAProvider() {
			LabCase labCase=new LabCase { PatNum=_patient.PatNum,Instructions="Shade A2" };
			LabCases.Insert(labCase);
			AssertNothing(Fill(SheetTypeEnum.LabSlip,new[] { ("PatNum",(object)_patient.PatNum),("LabCaseNum",(object)labCase.LabCaseNum) },"labcase.DateTimeDue","labcase.DateTimeCreated","appt.DateTime","prov.nameFormal","prov.stateLicence"));
			Assert.AreEqual("Shade A2",Fill(SheetTypeEnum.LabSlip,new[] { ("PatNum",(object)_patient.PatNum),("LabCaseNum",(object)labCase.LabCaseNum) },"labcase.Instructions").Values.Single());
		}

		///<summary>The specialist is named, without a day.</summary>
		[TestMethod]
		public void AReferral_WithoutADay() {
			Referral referral=new Referral { FName="Alex",LName="Sample",MName="",Title="",IsDoctor=false };
			Referrals.Insert(referral);
			Referrals.RefreshCache();
			RefAttaches.Insert(new RefAttach { PatNum=_patient.PatNum,ReferralNum=referral.ReferralNum,RefType=ReferralType.RefTo,Note="" });
			Assert.AreEqual("To: Alex Sample",Fill(SheetTypeEnum.PatientLetter,new[] { ("PatNum",(object)_patient.PatNum) },"To: [referredTo]").Values.Single().TrimEnd('\r','\n'));
		}
	}
}
