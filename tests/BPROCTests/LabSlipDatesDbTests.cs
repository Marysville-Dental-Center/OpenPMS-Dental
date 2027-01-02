// A lab slip's days that are not entered are empty, not 01/01/0001. Filled by the program itself (SheetFiller), on a scratch database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class LabSlipDatesDbTests {
		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			CultureInfo.CurrentCulture=new CultureInfo("en-US");
		}

		///<summary>Due, made, and the appointment's, as the slip has them.</summary>
		private static (string due,string made,string appointment) Fill(DateTime dateDue,DateTime dateMade,DateTime dateAppointment) {
			Patient patient=PatientT.CreatePatient(suffix:"LabSlip",lName:"Sample",fName:"Jane");
			Laboratory laboratory=new Laboratory { Description="Synthetic Lab",Phone="555-0123",Email="lab@example.com",Notes="",Address="",City="",State="",Zip="",WirelessPhone="" };
			Laboratories.Insert(laboratory);
			Appointment appointment=new Appointment { PatNum=patient.PatNum,AptStatus=dateAppointment.Year<1880 ? ApptStatus.Planned : ApptStatus.Scheduled,AptDateTime=dateAppointment,
				ProvNum=PrefC.GetLong(PrefName.PracticeDefaultProv),Pattern="/X/" };
			Appointments.Insert(appointment);
			LabCase labCase=new LabCase { PatNum=patient.PatNum,LaboratoryNum=laboratory.LaboratoryNum,ProvNum=PrefC.GetLong(PrefName.PracticeDefaultProv),Instructions="",DateTimeDue=dateDue,DateTimeCreated=dateMade,
				AptNum=appointment.AptNum };
			LabCases.Insert(labCase);
			Sheet sheet=SheetUtil.CreateSheet(SheetsInternal.GetSheetDef(SheetInternalType.LabSlip),patient.PatNum);
			sheet.SheetFields.RemoveAll(x => x.FieldName=="labcase.DateTimeDue" || x.FieldName=="labcase.DateTimeCreated" || x.FieldName=="appt.DateTime");
			foreach(string name in new[] { "labcase.DateTimeDue","labcase.DateTimeCreated","appt.DateTime" }) {
				sheet.SheetFields.Add(new SheetField { FieldType=SheetFieldType.OutputText,FieldName=name,FieldValue="" });
			}
			SheetParameter.SetParameter(sheet,"PatNum",patient.PatNum);
			SheetParameter.SetParameter(sheet,"LabCaseNum",labCase.LabCaseNum);
			SheetFiller.FillFields(sheet);
			string Get(string name) => sheet.SheetFields.Single(x => x.FieldName==name).FieldValue;
			return (Get("labcase.DateTimeDue"),Get("labcase.DateTimeCreated"),Get("appt.DateTime"));
		}

		[TestMethod]
		public void DaysThatAreNotEntered_AreEmpty() {
			Assert.AreEqual(("","",""),Fill(DateTime.MinValue,DateTime.MinValue,DateTime.MinValue));
		}

		[TestMethod]
		public void DaysThatAreEntered_AreAsBefore() {
			DateTime dateTime=new DateTime(2026,3,2,14,30,0);
			string text=dateTime.ToShortDateString()+"  "+dateTime.ToShortTimeString();
			Assert.AreEqual((text,text,text),Fill(dateTime,dateTime,dateTime));
		}
	}
}
