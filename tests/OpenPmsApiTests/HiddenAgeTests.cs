// PLAIN-READS (docs/port-notes/PLAIN-READS.md, "An age on a day"): what a user who may not see birth dates gets where the program needs an age: the minors of an eForm, a vital sign, the growth chart, a screening.
// No database exists in this suite: a window that asks it fails, as at a practice. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Rows;
using BPROCTests;
using Patient=OpenPmsDentalBusiness.Patient;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class HiddenAgeTests {
		private static readonly ApiRowTable _table=ApiRowTables.Get(typeof(Patient));
		private FakeApiServer _server=null!;
		private PrefsFilled _prefsFilled=null!;
		private Userod? _userodWas;
		private ApiTransport _transport=null!;

		[TestInitialize]
		public void TestInitialize() {
			_prefsFilled=new PrefsFilled();
			_userodWas=Security.CurUser;
			_server=ApiTestKit.StartServer();
			_server.Rows=new FakeRowsApi(ApiRowTables.All.ToArray());
			_transport=ApiTestKit.CreateTransport(_server.Address,new List<string>());
			ApiSession apiSession=ApiSession.Open(_transport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1",null);
			ApiRows.FuncGetSessionOverride=() => apiSession;
			ApiRouting.FuncIsReadRoutedOverride=x => true;
		}

		[TestCleanup]
		public void TestCleanup() {
			Security.CurUser=_userodWas;
			ApiRouting.FuncIsReadRoutedOverride=null;
			ApiRows.FuncGetSessionOverride=null;
			_transport.Dispose();
			_server.Dispose();
			_prefsFilled.Dispose();
		}

		///<summary>birthdate null: a patient without one.</summary>
		private long Add(DateTime? birthdate) {
			long patNum=_server.Rows!.Add(_table,new JsonObject { ["LName"]="Sample",["FName"]="Cal",["Birthdate"]=birthdate?.ToString("yyyy-MM-dd"),["SSN"]="",["PatStatus"]="Patient",["Gender"]="Male" });
			_server.Rows.ChangeElsewhere(_table,patNum,"AgeYears",birthdate==null ? (int?)null : Vitalsigns.GetAgeOnDateTaken(birthdate.Value,DateTime.Today));
			return patNum;
		}

		private void Hide() {
			_server.Rows!.ColumnsLeftOut=new HashSet<string> { nameof(Patient.Birthdate) };
		}

		#region The minors of an eForm
		///<summary>Which condition the window gives the form's fields when it opens.</summary>
		private static EnumEFormPatientMinor OpenForm(long patNum,DateTime dateFilled) {
			EnumEFormPatientMinor eFormPatientMinor=default;
			WpfGalleryKit.RunSta(() => {
				EFormField eFormField=new EFormField { FieldType=EnumEFormFieldType.TextField,ValueLabel="Parent or guardian's name",ValueLabelEnglish="Parent or guardian's name",ValueString="Jordan Sample",
					ConditionalParent=EFormMinorRules.PatientIsMinor,FontScale=100 };
				FrmEFormFillEdit frmEFormFillEdit=new FrmEFormFillEdit { Width=1000,Height=700,EFormCur=new EForm { PatNum=patNum,Description="Consent for Treatment",FormType=EnumEFormType.Consent,DateTimeShown=dateFilled,
					MaxWidth=450,SpaceBelowEachField=-1,SpaceToRightEachField=-1,IsNew=true,ListEFormFields=new List<EFormField> { eFormField } } };
				WpfGalleryKit.RaiseLoad(frmEFormFillEdit);
				eFormPatientMinor=eFormField.PatientMinor;
			});
			return eFormPatientMinor;
		}

		///<summary>The program ended here: the window asked a database for the birth date.</summary>
		[TestMethod]
		public void AFormOfToday_ShowsAMinorsFields_AsForAUserWhoSeesTheBirthDate() {
			DateTime dateToday=DateTime.Today;
			(DateTime? birthdate,EnumEFormPatientMinor expected)[] arrayCases={
				(dateToday.AddYears(-9),EnumEFormPatientMinor.Minor),(dateToday.AddYears(-18).AddDays(1),EnumEFormPatientMinor.Minor),(dateToday.AddYears(-18),EnumEFormPatientMinor.NotMinor),
				(dateToday.AddYears(-40),EnumEFormPatientMinor.NotMinor),(null,EnumEFormPatientMinor.NotMinor) };
			List<long> listPatNums=arrayCases.Select(x => Add(x.birthdate)).ToList();
			for(int i=0;i<arrayCases.Length;i++) {
				Assert.AreEqual(arrayCases[i].expected,OpenForm(listPatNums[i],dateToday),"seen, case "+i);
			}
			Hide();
			for(int i=0;i<arrayCases.Length;i++) {
				Assert.AreEqual(arrayCases[i].expected,OpenForm(listPatNums[i],dateToday),"hidden, case "+i);
			}
		}

		///<summary>Never "not a minor" by a guess: that hides the guardian's answers, and a save would empty them.</summary>
		[TestMethod]
		public void WhereTheAgeOnTheFormsDayIsNotSure_TheFieldsShow() {
			DateTime dateToday=DateTime.Today;
			long patNum=Add(dateToday.AddYears(-18).AddMonths(-1));
			long patNumNine=Add(dateToday.AddYears(-9));
			long patNumForty=Add(dateToday.AddYears(-40));
			Hide();
			Assert.AreEqual(EnumEFormPatientMinor.NotResolved,OpenForm(patNum,dateToday.AddMonths(-3)),"17 on that day, or 18");
			Assert.AreEqual(EnumEFormPatientMinor.Minor,OpenForm(patNum,dateToday.AddYears(-2)));
			Assert.AreEqual(EnumEFormPatientMinor.Minor,OpenForm(patNumNine,dateToday.AddMonths(-3)));
			Assert.AreEqual(EnumEFormPatientMinor.NotMinor,OpenForm(patNumForty,dateToday.AddMonths(-3)));
			Patient patient=Patients.GetPat(patNum);
			patient.AgeTold=null;
			Assert.IsNull(PatientAges.GetOnDay(patient,dateToday));
			Assert.AreEqual(EnumEFormPatientMinor.NotResolved,EFormMinorRules.Resolve(PatientAges.GetOnDay(patient,dateToday),18),"no age is told");
		}

		///<summary>The API counts the age of somebody who died to that day.</summary>
		[TestMethod]
		public void OfSomebodyWhoDied_TheAgeIsThatOfTheDay() {
			Hide();
			Patient patient=Patients.GetPat(Add(DateTime.Today.AddYears(-30)));
			patient.DateTimeDeceased=new DateTime(2020,6,15);
			patient.AgeTold=17;
			Assert.AreEqual((17,17),PatientAges.GetOnDay(patient,new DateTime(2020,6,15)));
			Assert.AreEqual((16,17),PatientAges.GetOnDay(patient,new DateTime(2020,6,14)));
			Assert.AreEqual((17,18),PatientAges.GetOnDay(patient,new DateTime(2021,6,14)));
		}
		#endregion The minors of an eForm

		#region Vital signs
		///<summary>Edit Vital Sign opened, and what stands in it for a height and a weight. Its message that the practice's list of codes is empty is closed.</summary>
		private (int age,string percentile,string interventions,bool isInterventions) OpenVitalSign(long patNum,Vitalsign vitalsign) {
			(int,string,string,bool) shown=default;
			//Everything but the patients is an empty list here: codes, interventions, medications.
			_server.FuncRaw=x => x.Method!="GET" || x.PathAndQuery.StartsWith("/api/v1/patients",StringComparison.Ordinal) ? null : new FakeRawAnswer { Status=200,ContentType="application/json",
				Body=System.Text.Encoding.UTF8.GetBytes("{\"Items\":[],\"Next\":null,\"ServerDateTime\":\"2026-12-01T00:00:00Z\"}") };
			WindowRig.Run(() => {
				vitalsign.PatNum=patNum;
				using FormVitalsignEdit2014 formVitalsignEdit2014=new FormVitalsignEdit2014 { VitalsignCur=vitalsign };
				WindowRig.Call(formVitalsignEdit2014,"FillWindow");
				WindowRig.Get<Control>(formVitalsignEdit2014,"textHeight").Text="50";
				WindowRig.Get<Control>(formVitalsignEdit2014,"textWeight").Text="70";
				WindowRig.Call(formVitalsignEdit2014,"CalcBMI");
				shown=(formVitalsignEdit2014.AgeOnDateTaken,WindowRig.Get<Control>(formVitalsignEdit2014,"textBMIPercentile").Text,WindowRig.Get<Control>(formVitalsignEdit2014,"groupInterventions").Text,true);
			});
			_server.FuncRaw=null;
			return shown;
		}

		///<summary>The program ended here too.</summary>
		[TestMethod]
		public void AVitalSign_Opens_AndIsClassedByTheAgeThatIsTold() {
			DateTime dateToday=DateTime.Today;
			long patNumChild=Add(dateToday.AddYears(-10));
			long patNumAdult=Add(dateToday.AddYears(-40));
			long patNumNone=Add(null);
			Vitalsign MakeNew() => new Vitalsign { IsNew=true,DateTaken=dateToday,Documentation="" };
			var seenChild=OpenVitalSign(patNumChild,MakeNew());
			var seenAdult=OpenVitalSign(patNumAdult,MakeNew());
			var seenNone=OpenVitalSign(patNumNone,MakeNew());
			Assert.AreEqual((10,40),(seenChild.age,seenAdult.age));
			Assert.AreNotEqual("-1",seenChild.percentile);
			Hide();
			Assert.AreEqual((seenChild.age,"-1",seenChild.interventions),Take(OpenVitalSign(patNumChild,MakeNew())),"the percentile goes by the month: the API works it out at the save");
			Assert.AreEqual(seenAdult,OpenVitalSign(patNumAdult,MakeNew()));
			Assert.AreEqual(seenNone,OpenVitalSign(patNumNone,MakeNew()));
			//One that is stored keeps the percentile that it has, as long as the measures are the stored ones.
			Assert.AreEqual("37",OpenVitalSign(patNumChild,new Vitalsign { VitalsignNum=4,DateTaken=dateToday,Documentation="",Height=50,Weight=70,BMIPercentile=37 }).percentile);
			Assert.AreEqual("-1",OpenVitalSign(patNumChild,new Vitalsign { VitalsignNum=4,DateTaken=dateToday,Documentation="",Height=49,Weight=70,BMIPercentile=37 }).percentile);
			//A birthday between that day and today decides between child and adult: neither.
			Assert.AreEqual(-1,OpenVitalSign(Add(dateToday.AddYears(-18)),new Vitalsign { VitalsignNum=4,DateTaken=dateToday.AddMonths(-3),Documentation="" }).age);
		}

		private static (int,string,string) Take((int age,string percentile,string interventions,bool isInterventions) shown) {
			return (shown.age,shown.percentile,shown.interventions);
		}
		#endregion Vital signs

		///<summary>The EHR window of the Chart and Edit Vaccine work for a user who may not see the birth date: the measures go by the age, which a patient with few columns has too.</summary>
		[TestMethod]
		public void TheEhrMeasures_AndAPatientWithFewColumns_GoByTheAge() {
			DateTime dateToday=DateTime.Today;
			long patNumTwo=Add(dateToday.AddYears(-2));
			long patNumForty=Add(dateToday.AddYears(-40));
			long patNumNone=Add(null);
			string Ask(long patNum) {
				Patient patient=Patients.GetPat(patNum);
				bool Call(string method,params object[] arrayArgs) => (bool)typeof(EhrMeasures).GetMethod(method,System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic)!.Invoke(null,arrayArgs)!;
				return Call("IsBirthdateMissing",patient)+" "+Call("IsAgeAtLeastAtLastVisit",patient,3,new List<DateTime>(),dateToday)+" "+Call("IsAgeFrom6To64",patient,dateToday)+" "+Patients.GetLim(patNum).Age;
			}
			string[] arraySeen=new[] { patNumTwo,patNumForty }.Select(Ask).ToArray();
			CollectionAssert.AreEqual(new[] { "False False False 2","False True True 40" },arraySeen);
			Hide();
			CollectionAssert.AreEqual(arraySeen,new[] { patNumTwo,patNumForty }.Select(Ask).ToArray());
			StringAssert.StartsWith(Ask(patNumNone),"True ","nobody entered one");
		}

		///<summary>The age group by the age that is told. In the first year of life it could be either of two, so it is left out, also from a second request of the same window.</summary>
		[TestMethod]
		public void AnInfobuttonRequest_HasTheAgeGroup_ButNotOfABaby() {
			long patNumBaby=Add(DateTime.Today.AddMonths(-5));
			long patNumChild=Add(DateTime.Today.AddYears(-9));
			Hide();
			Security.CurUser=new Userod { UserNum=7,UserName="Example" };//the request names who asks
			string[] Ask(long patNum) {
				string[] arrayTexts=new string[2];
				WindowRig.Run(() => {
					using FormInfobutton formInfobutton=new FormInfobutton { PatientCur=Patients.GetPat(patNum) };
					WindowRig.Call(formInfobutton,"FillLanguageCombos");
					WindowRig.Get<System.Windows.Forms.ComboBox>(formInfobutton,"comboPatLang").SelectedIndex=0;
					WindowRig.Get<System.Windows.Forms.ComboBox>(formInfobutton,"comboProvLang").SelectedIndex=0;
					for(int i=0;i<arrayTexts.Length;i++) {
						arrayTexts[i]=(string)typeof(FormInfobutton).GetMethod("GenerateKnowledgeRequestNotification",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(formInfobutton,null)!;
					}
					Assert.IsFalse(formInfobutton.PatientCur.IsBirthdateTold);
				});
				return arrayTexts;
			}
			foreach(string text in Ask(patNumChild)) {
				StringAssert.Contains(text,"D002648");//MeSH: Child
			}
			foreach(string text in Ask(patNumBaby)) {
				StringAssert.Contains(text,"30525-0");//the age
				Assert.IsFalse(text.Contains("46251-5"),"the age group");
			}
		}

		///<summary>Its save keeps the age, and no birth date that this user never saw.</summary>
		[TestMethod]
		public void AScreening_HasTheAge_AndNoBirthDate() {
			long patNum=Add(DateTime.Today.AddYears(-8));
			OpenPmsDentalBusiness.Screen screen=new OpenPmsDentalBusiness.Screen();
			Screens.SetFromPatient(screen,Patients.GetPat(patNum));
			Assert.AreEqual((DateTime.Today.AddYears(-8),(byte)8),(screen.Birthdate,screen.Age));
			Hide();
			Screens.SetFromPatient(screen,Patients.GetPat(patNum));
			Assert.AreEqual((DateTime.MinValue,(byte)8),(screen.Birthdate,screen.Age));
		}
	}
}
