// READS-EHR, part 7 (docs/port-notes/READS-EHR.md): the patient list of the EHR windows shows the same through the OpenPMS API as from the database, for each kind of condition and for several together. Through the
// window, with made-up rows; the API's answers are made by StandIn from the rows of the database for what the question asks, so a condition that is lost on the way shows at once.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using CodeBase;
using DataConnectionBase;
using EhrLaboratories;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ReportsArea;
using OpenPmsTestsShared;
using UnitTestsCore;
using ApiException=OpenPmsDentalBusiness.Api.ApiException;
using Crud=OpenPmsDentalBusiness.Crud;
using ReportRunRequest=OpenPmsDentalBusiness.Api.ReportRunRequest;

namespace BPROCTests {
	[TestClass]
	public class ReportsByApiEhrListDbTests:ReportsByApiDbTestsBase {
		private const string LOAD="FormPatListResults_Load";
		private readonly string _code=Unique("L");
		private readonly string _name=Unique("Sample ");
		private readonly List<Patient> _listPatients=new List<Patient>();

		///<summary>Three patients in two clinics and in none: each with a problem, a medication, an allergy and a lab result of each kind; what the last one has is without a day.</summary>
		[TestInitialize]
		public void MakeListRows() {
			long diseaseDefNum=Crud.DiseaseDefCrud.Insert(new DiseaseDef { DiseaseName=_name,ICD9Code="",SnomedCode=_code,Icd10Code="" });
			long allergyDefNum=AllergyDefT.CreateAllergyDef(_name).AllergyDefNum;
			long medicationNum=Medications.Insert(new Medication { MedName=_name });
			DiseaseDefs.RefreshCache();
			int count=0;
			foreach(long clinicNum in new[] { _clinicMain.ClinicNum,_clinicOther.ClinicNum,0 }) {
				count++;
				Patient patient=PatientT.CreatePatient(lName:_name,fName:"Person"+count,clinicNum:clinicNum,birthDate:DateTime.Today.AddYears(-30-count).AddDays(-20));
				DataCore.NonQ("UPDATE patient SET Gender="+(count-1)+",PreferContactConfidential="+(int)(count==2 ? ContactMethod.Email : ContactMethod.WirelessPh)+" WHERE PatNum="+POut.Long(patient.PatNum));
				_listPatients.Add(patient);
				DateTime date=count==3 ? DateTime.MinValue : new DateTime(2026,6,20+count);
				Crud.DiseaseCrud.Insert(new Disease { PatNum=patient.PatNum,DiseaseDefNum=diseaseDefNum,DateStart=date,PatNote="" });
				MedicationPats.Insert(new MedicationPat { PatNum=patient.PatNum,MedicationNum=medicationNum,DateStart=date });
				Crud.AllergyCrud.Insert(new Allergy { PatNum=patient.PatNum,AllergyDefNum=allergyDefNum,DateAdverseReaction=date,Reaction="" });
				long ehrLabNum=Crud.EhrLabCrud.Insert(new EhrLab { PatNum=patient.PatNum });
				foreach(HL70125 hL70125 in Enum.GetValues<HL70125>()) {
					Crud.EhrLabResultCrud.Insert(new EhrLabResult { EhrLabNum=ehrLabNum,ObservationIdentifierID=_code,ValueType=hL70125,ObservationDateTime=count==3 ? "" : "202606"+(20+count)+"093000-0500",
						ObservationValueCodedElementID="C"+count,ObservationValueDateTime=hL70125==HL70125.TS ? "2026010"+count+"120000" : "2026010"+count,ObservationValueTime=TimeSpan.FromHours(9+count),
						ObservationValueComparator="<",ObservationValueNumber1=count,ObservationValueSeparatorOrSuffix="/",ObservationValueNumber2=10,ObservationValueNumeric=count+0.5,ObservationValueText="Text "+count });
				}
			}
		}

		private static EhrPatListElement2014 Make(EhrRestrictionType ehrRestrictionType,string compareString="",EhrOperand ehrOperand=EhrOperand.Equals,int dayFrom=0,int dayTo=0) {
			return new EhrPatListElement2014 { Restriction=ehrRestrictionType,CompareString=compareString,Operand=ehrOperand,StartDate=dayFrom==0 ? DateTime.MinValue : new DateTime(2026,6,dayFrom),
				EndDate=dayTo==0 ? DateTime.MinValue : new DateTime(2026,6,dayTo) };
		}

		private EhrPatListElement2014 MakeLab(HL70125 hL70125,string labValue,EhrOperand ehrOperand=EhrOperand.Equals,int dayFrom=0,int dayTo=0) {
			EhrPatListElement2014 ehrPatListElement2014=Make(EhrRestrictionType.LabResult,_code,ehrOperand,dayFrom,dayTo);
			ehrPatListElement2014.LabValueType=hL70125;
			ehrPatListElement2014.LabValue=labValue;
			return ehrPatListElement2014;
		}

		///<summary>Back from the question to what the window has: whatever does not arrive, or in another form than the specification's, is missed here.</summary>
		private static EhrPatListElement2014 Read(EhrPatientListCondition ehrPatientListCondition) {
			EhrPatListElement2014 ehrPatListElement2014=new EhrPatListElement2014 { Restriction=Enum.Parse<EhrRestrictionType>(ehrPatientListCondition.Field),CompareString=ehrPatientListCondition.Values[0].ToString(),
				Operand=ehrPatientListCondition.Compare switch { "After" => EhrOperand.GreaterThan,"Before" => EhrOperand.LessThan,"Equals" => EhrOperand.Equals,"Contains" => EhrOperand.Equals,
					_ => throw new AssertFailedException(ehrPatientListCondition.Compare) },
				StartDate=ToDay(ehrPatientListCondition.DateFrom),EndDate=ToDay(ehrPatientListCondition.DateTo) };
			Assert.AreEqual(ehrPatListElement2014.Restriction==EhrRestrictionType.Medication,ehrPatientListCondition.Compare=="Contains");
			Assert.AreEqual(ehrPatListElement2014.Restriction==EhrRestrictionType.LabResult,ehrPatientListCondition.ValueKind!=null);
			if(ehrPatListElement2014.Restriction==EhrRestrictionType.Gender) {
				Assert.AreEqual("Male,Female,Unknown,Other",string.Join(",",ehrPatientListCondition.Values));
			}
			else {
				Assert.AreEqual(1,ehrPatientListCondition.Values.Count);
			}
			if(ehrPatientListCondition.ValueKind!=null) {
				ehrPatListElement2014.LabValueType=Enum.Parse<HL70125>(ehrPatientListCondition.ValueKind);
				ehrPatListElement2014.LabValue=ehrPatientListCondition.Value?.ToString()??"";
			}
			return ehrPatListElement2014;
		}

		private static DateTime ToDay(string? text) {
			return text==null ? DateTime.MinValue : DateTime.ParseExact(text,"yyyy-MM-dd",CultureInfo.InvariantCulture);
		}

		protected override JsonObject StandIn(string report,ReportRunRequest reportRunRequest) {
			Assert.AreEqual("EhrPatientList",report);
			List<EhrPatListElement2014> listElements=GetOption(reportRunRequest,"Where",new List<EhrPatientListCondition>()).ConvertAll(Read);
			List<string> listColumns=new List<string> { "PatNum:Patient","LName:Text","FName:Text" };
			for(int i=0;i<listElements.Count;i++) {
				listColumns.AddRange((listElements[i].Restriction switch {
					EhrRestrictionType.Birthdate => new[] { "Birthdate_#:Date","Age_#:Age" },
					EhrRestrictionType.LabResult => new[] { "LabValue_#:Text","LabDate_#:Text" },
					EhrRestrictionType.Gender => new[] { "Gender_#:Text" },
					EhrRestrictionType.CommPref => new[] { "CommPref_#:Text" },
					_ => new[] { listElements[i].Restriction+"Date_#:Date" },
				}).Select(x => x.Replace("#",i.ToString(CultureInfo.InvariantCulture))));
			}
			ReportStandInTable table=new ReportStandInTable("Patients","",listColumns.ToArray());
			foreach(DataRow row in EhrPatListElements.GetListOrderBy2014(listElements,Clinics.GetClinicNumsOfAll(Security.CurUser)).Rows) {
				table.Add(listColumns.Select((x,i) => ToAnswer(x,row[i])).ToArray());
			}
			return ReportStandIn.MakeRun(report,new[] { table });
		}

		private static object? ToAnswer(string column,object value) {
			if(column.StartsWith("Gender",StringComparison.Ordinal)) {
				return ((PatientGender)Convert.ToInt32(value)).ToString();
			}
			if(column.StartsWith("CommPref",StringComparison.Ordinal)) {
				return ((ContactMethod)Convert.ToInt32(value)).ToString();
			}
			if(value is DateTime date) {
				return date.Year<1880 ? null : (object)date;
			}
			return column.EndsWith(":Text",StringComparison.Ordinal) ? (value.ToString()=="" ? null : Convert.ToString(value,CultureInfo.InvariantCulture)) : (object)Convert.ToInt64(value);
		}

		///<summary>The names that the window shows to the administrator; the other two users are compared as well.</summary>
		private string Compare(params EhrPatListElement2014[] arrayElements) {
			List<string> listShown=CompareGrids(() => new FormPatListResultsEHR2014(arrayElements.ToList()),LOAD,form => { });
			Assert.IsFalse(listShown[2].Contains("Person2"),"A user who is limited to another clinic.");
			return string.Join(" ",new[] { "Person1","Person2","Person3" }.Where(x => listShown[0].Contains(x)));
		}

		[TestMethod]
		public void EachCondition_ShowsTheSame() {
			EhrPatListElement2014 problem=Make(EhrRestrictionType.Problem,_code);//in each list: only the patients of this test
			Assert.AreEqual("Person1 Person2 Person3",Compare(problem));
			Assert.AreEqual("Person2",Compare(problem,Make(EhrRestrictionType.Birthdate,"32")));
			Assert.AreEqual("Person2 Person3",Compare(problem,Make(EhrRestrictionType.Birthdate,"31",EhrOperand.GreaterThan)));
			Assert.AreEqual("Person1",Compare(problem,Make(EhrRestrictionType.Birthdate,"32",EhrOperand.LessThan)));
			Assert.AreEqual("Person1 Person2 Person3",Compare(problem,Make(EhrRestrictionType.Gender)));
			Assert.AreEqual("Person2",Compare(problem,Make(EhrRestrictionType.CommPref,"Email")));
			Assert.AreEqual("Person1 Person2 Person3",Compare(Make(EhrRestrictionType.Medication,_name.Substring(3).ToUpperInvariant())));
			Assert.AreEqual("Person1 Person2 Person3",Compare(Make(EhrRestrictionType.Allergy,_name)));
			foreach((EhrRestrictionType ehrRestrictionType,string text) in new[] { (EhrRestrictionType.Problem,_code),(EhrRestrictionType.Medication,_name),(EhrRestrictionType.Allergy,_name) }) {
				Assert.AreEqual("Person1",Compare(Make(ehrRestrictionType,text,dayTo:21)));
				Assert.AreEqual("Person2",Compare(Make(ehrRestrictionType,text,dayFrom:22)));
				Assert.AreEqual("Person1 Person2",Compare(Make(ehrRestrictionType,text,dayFrom:21,dayTo:22)));
			}
		}

		[TestMethod]
		public void EachKindOfLabValue_ShowsTheSame() {
			foreach((HL70125 hL70125,string first,string second) in new[] { (HL70125.DT,"2026-01-01","2026-01-02"),(HL70125.TS,"20260101120000","20260102120000"),(HL70125.TM,"10:00","11:00:00"),(HL70125.NM,"1.5","2.5") }) {
				Assert.AreEqual("Person2",Compare(MakeLab(hL70125,second)),hL70125.ToString());
				Assert.AreEqual("Person2 Person3",Compare(MakeLab(hL70125,first,EhrOperand.GreaterThan)),hL70125.ToString());
				Assert.AreEqual("Person1",Compare(MakeLab(hL70125,second,EhrOperand.LessThan)),hL70125.ToString());
			}
			//A code is looked for as it is, whatever comparison was chosen; the value of the others is only shown.
			Assert.AreEqual("Person2",Compare(MakeLab(HL70125.CE,"C2",EhrOperand.GreaterThan)));
			Assert.AreEqual("Person2",Compare(MakeLab(HL70125.CWE,"C2",EhrOperand.LessThan)));
			foreach(HL70125 hL70125 in new[] { HL70125.SN,HL70125.FT,HL70125.ST,HL70125.TX }) {
				Assert.AreEqual("Person1 Person2 Person3",Compare(MakeLab(hL70125,"not looked at",EhrOperand.GreaterThan)),hL70125.ToString());
			}
			Assert.AreEqual("Person1",Compare(MakeLab(HL70125.NM,"",EhrOperand.GreaterThan,dayTo:21)),"nothing is 0");
		}

		///<summary>The same kind may stand there twice, and the columns stay in the order of the conditions.</summary>
		[TestMethod]
		public void SeveralTogether_ShowTheSame() {
			Assert.AreEqual("Person1",Compare(MakeLab(HL70125.NM,"1",EhrOperand.GreaterThan),Make(EhrRestrictionType.Gender),Make(EhrRestrictionType.Birthdate,"25",EhrOperand.GreaterThan),
				Make(EhrRestrictionType.Problem,_code,dayFrom:1),Make(EhrRestrictionType.CommPref,"WirelessPh"),MakeLab(HL70125.ST,""),Make(EhrRestrictionType.Medication,_name),
				Make(EhrRestrictionType.Birthdate,"32",EhrOperand.LessThan),Make(EhrRestrictionType.Allergy,_name,dayTo:30)));
			Assert.AreEqual(1,_listAsked.Count,"One question for all of it.");
		}

		///<summary>A problem, a medication or an allergy without a day has none; it said 1/1/0001.</summary>
		[TestMethod]
		public void WithoutADay_NoneIsShown() {
			WindowRig.Run(() => {
				using FormPatListResultsEHR2014 form=new FormPatListResultsEHR2014(new List<EhrPatListElement2014> { Make(EhrRestrictionType.Problem,_code),MakeLab(HL70125.NM,"0",EhrOperand.GreaterThan) });
				WindowRig.Call(form,LOAD);
				GridOD gridOD=WindowRig.Get<GridOD>(form,"gridMain");
				CollectionAssert.AreEquivalent(new[] { new DateTime(2026,6,21).ToShortDateString(),new DateTime(2026,6,22).ToShortDateString(),"" },gridOD.ListGridRows.Select(x => x.Cells[2].Text).ToArray());
				//Sorted by the number, and the names as names: the strategy of the value stood at the column before it
				Assert.AreEqual(GridSortingStrategy.StringCompare,gridOD.Columns[1].SortingStrategy);
				Assert.AreEqual(GridSortingStrategy.DateParse,gridOD.Columns[2].SortingStrategy);
				Assert.AreEqual(GridSortingStrategy.AmountParse,gridOD.Columns[3].SortingStrategy);
			});
		}

		///<summary>What the service can't be asked is said, and nothing is asked: neither another list nor one that lacks a condition.</summary>
		[TestMethod]
		public void WhatCannotBeAsked_IsSaid() {
			string Open(params EhrPatListElement2014[] arrayElements) {
				RouteByApi();
				return RunWindow(() => {
					using FormPatListResultsEHR2014 form=new FormPatListResultsEHR2014(arrayElements.ToList());
					WindowRig.Call(form,LOAD);
				}).title;
			}
			long CountEvents() => PIn.Long(DataCore.GetScalar("SELECT COUNT(*) FROM ehrmeasureevent WHERE EventType="+(int)EhrMeasureEventType.PatientList));
			long countBefore=CountEvents();
			StringAssert.Contains(Open(MakeLab(HL70125.DT,"last year")),"The lab value for "+_code+" must be a date");
			StringAssert.Contains(Open(MakeLab(HL70125.DT,"")),"must be a date");
			StringAssert.Contains(Open(MakeLab(HL70125.TM,"25:00")),"must be a time of day");
			StringAssert.Contains(Open(MakeLab(HL70125.NM,"many")),"must be a number");
			StringAssert.Contains(Open(Enumerable.Repeat(Make(EhrRestrictionType.Gender),21).ToArray()),"20");
			Assert.AreEqual(0,_listAsked.Count);
			Assert.AreEqual(countBefore,CountEvents(),"No list was made.");
			Assert.AreEqual("",Open(Make(EhrRestrictionType.Problem,_code,dayFrom:22,dayTo:21)));
			Assert.AreEqual(0,_listAsked.Count,"A period that ends before it begins has nobody in it, from the database either.");
			Assert.AreEqual(countBefore+1,CountEvents());
		}

		///<summary>The question as the specification writes it.</summary>
		[TestMethod]
		public void TheQuestion_IsWrittenAsTheSpecificationHasIt() {
			string Get(EhrPatListElement2014 ehrPatListElement2014) => EhrPatientList.MakeRequest(new List<EhrPatListElement2014> { ehrPatListElement2014 }).Options!.Value.GetProperty("Where")[0].GetRawText();
			Assert.AreEqual("{\"Field\":\"Birthdate\",\"Compare\":\"After\",\"Values\":[40]}",Get(Make(EhrRestrictionType.Birthdate,"40",EhrOperand.GreaterThan)));
			Assert.AreEqual("{\"Field\":\"Gender\",\"Compare\":\"Equals\",\"Values\":[\"Male\",\"Female\",\"Unknown\",\"Other\"]}",Get(Make(EhrRestrictionType.Gender)));
			Assert.AreEqual("{\"Field\":\"Medication\",\"Compare\":\"Contains\",\"Values\":[\"Sample\"],\"DateFrom\":\"2026-06-21\",\"DateTo\":\"2026-06-22\"}",Get(Make(EhrRestrictionType.Medication,"Sample",dayFrom:21,dayTo:22)));
			string Lab(string rest) => "{\"Field\":\"LabResult\",\"Compare\":\""+rest;
			string values="\",\"Values\":[\""+_code+"\"],\"ValueKind\":\"";
			Assert.AreEqual(Lab("Before"+values+"DT\",\"Value\":\"2026-12-31\"}"),Get(MakeLab(HL70125.DT,new DateTime(2026,12,31).ToShortDateString(),EhrOperand.LessThan)));
			Assert.AreEqual(Lab("Equals"+values+"TM\",\"Value\":\"14:30:00\"}"),Get(MakeLab(HL70125.TM,"14:30")));
			Assert.AreEqual(Lab("After"+values+"NM\",\"Value\":12.5}"),Get(MakeLab(HL70125.NM,(12.5).ToString(CultureInfo.CurrentCulture),EhrOperand.GreaterThan)));
			Assert.AreEqual(Lab("Equals"+values+"SN\"}"),Get(MakeLab(HL70125.SN,"7",EhrOperand.LessThan)));
		}

		///<summary>A birth date that the service left out is a mask, on the screen, on paper and in a file; an answer that lacks a column is refused.</summary>
		[TestMethod]
		public void ABirthDateThatWasLeftOut_IsAMask() {
			List<EhrPatListElement2014> listElements=new List<EhrPatListElement2014> { Make(EhrRestrictionType.Birthdate,"30",EhrOperand.GreaterThan) };
			ReportAnswer MakeAnswer(params string[] arrayColumns) {
				ReportStandInTable table=new ReportStandInTable("Patients","",new[] { "PatNum:Patient","LName:Text","FName:Text" }.Concat(arrayColumns).ToArray());
				table.Add(new object?[] { _listPatients[0].PatNum,_name,"Person1",null,31 }.Take(3+arrayColumns.Length).ToArray());
				return new ReportAnswer(ReportStandIn.ToRun(ReportStandIn.MakeRun("EhrPatientList",new[] { table })));
			}
			EhrPatientList ehrPatientList=EhrPatientList.FromAnswer(MakeAnswer("Birthdate_0:Date:Masked","Age_0:Age"),listElements);
			Assert.IsTrue(ehrPatientList.IsBirthdateLeftOut);
			Assert.AreEqual("31",ehrPatientList.Table.Rows[0][4].ToString());
			Assert.IsFalse(EhrPatientList.FromAnswer(MakeAnswer("Birthdate_0:Date","Age_0:Age"),listElements).IsBirthdateLeftOut);
			Assert.ThrowsExactly<ApiException>(() => EhrPatientList.FromAnswer(MakeAnswer("Birthdate_0:Date"),listElements));
			GridCellPatientField gridCellPatientField=new GridCellPatientField(PatientFieldShown.BirthdateLeftOut(_listPatients[0].PatNum,OpenPmsDentalBusiness.Api.PatientsArea.PatientImports.FieldViewPlace.EhrPatientList));
			Assert.AreEqual(Patients.GetBirthdateMask(),gridCellPatientField.Text);
			Assert.AreEqual(Patients.GetBirthdateMask(),gridCellPatientField.TextFile,"A blank would say that there is none.");
		}
	}
}
