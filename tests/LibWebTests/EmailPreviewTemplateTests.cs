// The e-mail template test of the legacy UnitTests project (UnitTests/UnitTests/EmailTests.cs,
// EmailPreviewControl_ReplaceTemplateFields_AreAllReplacementStringsReplaced), moved here by package S0-T of the .NET 10 plan because it needs the
// program (EmailPreviewControl) and the WPF controls (FrmMessageReplacements). The other 26 tests of that class are in
// tests/LibraryUpdateTests/EmailMessagesTests.cs. The test keeps its name and its arrange, act and assert; only the harness changed: the scratch
// database of ScratchDb.cs (s0t_, built from the seed dump) instead of the legacy unittest database and TestBase. No window is shown.
// One correction to the legacy test's field selection: it leaves out MessageReplaceType.ProgramLink, the fork's type for fields only program
// links replace, which the e-mail windows never offer (see the comment in the test). Two tests of S0-T follow it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace LibWebTests {
	[TestClass]
	public class EmailPreviewTemplateTests {
		#region Harness
		private static readonly string DB_NAME=ScratchDb.Name("web");
		private static string _skipReason;
		private static bool _isBuilt;
		private bool _isUnitTestOld;

		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			ODInitialize.Initialize();
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			try {
				ScratchDb.DropStale();
				_isBuilt=true;
				ScratchDb.Create(DB_NAME);
			}
			catch(Exception ex) {
				_skipReason="Could not build the scratch database: "+ex.GetBaseException().Message;
			}
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(!_isBuilt || Environment.GetEnvironmentVariable("S0T_KEEP_DB")=="1") {
				return;
			}
			try {
				ScratchDb.Drop(DB_NAME);
			}
			catch(Exception) {
				//A later run drops it once it is stale.
			}
		}

		///<summary>What the legacy TestBase did before every test: the unit test flag, the unit test user and the preferences an earlier test
		///changed put back.</summary>
		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
			_isUnitTestOld=ODBuild.IsUnitTest;
			ODBuild.IsUnitTest=true;//Causes FormFriendlyException to throw rather than displaying a MessageBox.
			ScratchDb.Connect(DB_NAME);
			ScratchDb.SetUnitTestUser();
			PrefT.RevertPrefChanges();
			AgingData.ActionGetAgingDataInvoked=null;
		}

		///<summary>What the legacy TestBase did after every test.</summary>
		[TestCleanup]
		public void TestCleanup() {
			if(_skipReason!=null) {
				return;
			}
			DefT.ResetDefs();
			ODBuild.IsUnitTest=_isUnitTestOld;
		}
		#endregion Harness

		[TestMethod]
		public void EmailPreviewControl_ReplaceTemplateFields_AreAllReplacementStringsReplaced() {
			string suffix=MethodBase.GetCurrentMethod().Name;
			Patient pat=PatientT.CreatePatient(suffix);
			ReferralT.CreateReferral(pat.PatNum);//LoadTemplate(...) will use this referral.
			RecallT.CreateRecall(pat.PatNum,0,DateTime.Now,new Interval());//LoadTemplate(...) will use this recall.
			string subject="";
			List<MessageReplaceType> listMessageReplaceTypes=Enum.GetValues(typeof(MessageReplaceType)).Cast<MessageReplaceType>().ToList();
			listMessageReplaceTypes.Remove(MessageReplaceType.PaymentPlan);
			//S0-T: ProgramLink (the fork's B-SHELL type, added after this legacy test was written) lists [SelectedProcNums], which only program
			//links replace. The e-mail windows never pass this type to the picker, so the picker never offers that field for e-mail; leave it out,
			//as PaymentPlan above.
			listMessageReplaceTypes.Remove(MessageReplaceType.ProgramLink);
			List<FrmMessageReplacements.ReplacementField> listReplacementFields=FrmMessageReplacements.GetReplacementFieldList(true,listMessageReplaceTypes);
			for(int i=0;i<listReplacementFields.Count;i++){
				if(listReplacementFields[i].IsSupported){
					subject+=listReplacementFields[i].FieldName;
				}
			}
			subject=EmailPreviewControl.ReplaceTemplateFields(subject,pat,null,Clinics.GetClinic(pat.ClinicNum));
			Assert.IsFalse(subject.Any(x => x==']' || x=='['));
		}

		///<summary>S0-T: every field the e-mail windows offer (FormEmailTemplateEdit's subject and body pickers and FormEmailEdit's body picker pass
		///these five types) is replaced, one field at a time so a failure names the field. [ClinicNumCur] is among them; [SelectedProcNums] is
		///not.</summary>
		[TestMethod]
		public void EmailPreviewControl_ReplaceTemplateFields_EveryFieldTheEmailWindowsOffer() {
			Patient pat=PatientT.CreatePatient(MethodBase.GetCurrentMethod().Name);
			List<MessageReplaceType> listMessageReplaceTypes=new List<MessageReplaceType> {
				MessageReplaceType.Appointment,MessageReplaceType.Office,MessageReplaceType.Patient,MessageReplaceType.User,MessageReplaceType.Misc };
			List<FrmMessageReplacements.ReplacementField> listReplacementFields=FrmMessageReplacements.GetReplacementFieldList(true,listMessageReplaceTypes)
				.FindAll(x => x.IsSupported);
			Assert.IsTrue(listReplacementFields.Any(x => x.FieldName=="[ClinicNumCur]"));
			Assert.IsFalse(listReplacementFields.Any(x => x.FieldName==ProgramLinkSelectedProcs.FIELD));
			for(int i=0;i<listReplacementFields.Count;i++) {
				string text=EmailPreviewControl.ReplaceTemplateFields("x"+listReplacementFields[i].FieldName+"x",pat,null,Clinics.GetClinic(pat.ClinicNum));
				Assert.IsFalse(text.Contains("[") || text.Contains("]"),listReplacementFields[i].FieldName+" is offered for e-mail but not replaced: "+text);
			}
		}

		///<summary>EMAIL-VALUES: every field shows as it is written in an HTML template too: those of the patient, the guarantor, the family, the referral, the office.</summary>
		[TestMethod]
		public void EmailPreviewControl_ReplaceTemplateFields_ValuesShowAsTheyAreWritten() {
			const string NAME="<b>[[img:a.png]]</b> & Co";
			Patient pat=PatientT.CreatePatient(NAME);
			Patient patOld=pat.Copy();
			pat.FName=NAME;
			pat.LName=NAME;
			pat.Address=NAME;
			Patients.Update(pat,patOld);
			ReferralT.CreateReferral(pat.PatNum);
			DataCore.NonQ("UPDATE referral SET FName='"+POut.String(NAME)+"',IsDoctor=1");
			Referrals.RefreshCache();
			foreach(string field in new[] { "[NameF]","[LName]","[NameFL]","[Address]","[GuarantorNameF]","[GuarantorAddress]","[FamilyList]","[ReferredFromProvInitialNameF]" }) {
				string plain=EmailPreviewControl.ReplaceTemplateFields("x "+field+" x",pat,null,null);
				StringAssert.Contains(plain,NAME,field);
				string xhtml=MarkupEdit.TranslateToXhtml(EmailPreviewControl.ReplaceTemplateFields("x "+field+" x",pat,null,null,EmailType.Html),isPreviewOnly:false,isEmail:true,canAggregate:false);
				Assert.IsFalse(xhtml.Contains("<b>") || xhtml.Contains("<img"),field+": "+xhtml);
				StringAssert.Contains(System.Net.WebUtility.HtmlDecode(xhtml).Replace("\u200B",""),plain,field);
				string html=EmailPreviewControl.ReplaceTemplateFields("x "+field+" x",pat,null,null,EmailType.RawHtml);
				Assert.IsFalse(html.Contains("<") || html.Contains("[["),field+": "+html);
				Assert.AreEqual(plain,System.Net.WebUtility.HtmlDecode(html),field);
			}
		}

		///<summary>EMAIL-VALUES: a value with a "$" is filled in as it is elsewhere too: the practice's address in the disclaimer and a parameter of a report.</summary>
		[TestMethod]
		public void Values_WithADollarSign_AreFilledInAsTheyAre() {
			PrefT.UpdateBool(PrefName.EmailDisclaimerIsOn,true);
			PrefT.UpdateString(PrefName.EmailDisclaimerTemplate,"From [PostalAddress].");
			PrefT.UpdateString(PrefName.PracticeTitle,"$0 $& $1 Dental");
			StringAssert.StartsWith(EmailMessages.GetEmailDisclaimer(0),"From $0 $& $1 Dental\r\n");
			OpenPmsDental.ReportingComplex.ParameterField parameterField=new OpenPmsDental.ReportingComplex.ParameterField("a",OpenPmsDental.ReportingComplex.FieldValueType.String,"","a","LName='?'");
			parameterField.CurrentValues=new System.Collections.ArrayList { "$0 $& A" };
			parameterField.ApplyParamValues();
			Assert.AreEqual("( LName='$0 $& A')",parameterField.OutputValue);
		}

		///<summary>A first name that is the name of a field stays as it is in an e-mail's subject and body, a text, a postcard and the message about a declined card.</summary>
		[TestMethod]
		public void Values_ThatAreTheNameOfAField_StayAsTheyAre() {
			Patient pat=PatientT.CreatePatient(MethodBase.GetCurrentMethod().Name);
			Patient patOld=pat.Copy();
			pat.FName="[SSN]";
			pat.LName="[GuarantorNameF]";
			pat.Preferred="[date]";
			pat.SSN="900000001";
			Patients.Update(pat,patOld);
			foreach(EmailType emailType in new[] { EmailType.Regular,EmailType.Html,EmailType.RawHtml }) {
				string text=EmailPreviewControl.ReplaceTemplateFields("[NameF] [LName] [GuarantorNameF] [SSN]",pat,null,null,emailType);
				Assert.AreEqual("[SSN] [GuarantorNameF] [SSN] 900000001",System.Net.WebUtility.HtmlDecode(text).Replace("\u200B",""),emailType.ToString());
			}
			Appointment appointment=new Appointment { AptDateTime=new DateTime(2026,3,2,10,30,0) };
			PrefT.UpdateString(PrefName.ConfirmTextMessage,"[NameF] [NamePreferredOrFirst]: [date]");
			PrefT.UpdateString(PrefName.ConfirmPostcardMessage,"[NameF], [date]");
			string date=appointment.AptDateTime.ToString(PrefC.PatientCommunicationDateFormat);
			Assert.AreEqual("[SSN] [date]: "+date,PatComm.BuildConfirmMessage(ContactMethod.TextMessage,pat,appointment));
			Assert.AreEqual("[SSN], "+date,PatComm.BuildConfirmMessage(ContactMethod.Mail,pat,appointment));
			pat.Preferred="[CardLast4]";
			Assert.AreEqual("[CardLast4] 1234 [SSN]",RecurringChargeFailEmails.ReplaceTemplateTags("[NamePref] [CardLast4] [NameF]",pat,5,"1234",DateTime.Today,null));
		}

		///<summary>The terms of a payment plan, as they are printed on its sheet and in the markup and the HTML of an e-mail.</summary>
		[TestMethod]
		public void PayPlanTerms_ShowThePaymentAsItIs() {
			PrefT.UpdateString(PrefName.PayPlanTermsAndConditions,"[NumOfPayments] payments of [PaymentAmt] at [APR]%.");
			PayPlan payPlan=new PayPlan { PayAmt=50,NumberOfPayments=6,APR=0 };
			foreach(EmailType emailType in new[] { EmailType.Regular,EmailType.Html,EmailType.RawHtml }) {
				Assert.AreEqual("6 payments of "+50.0.ToString("C")+" at 0%.",PayPlans.GetTermsAndConditionsString(payPlan,null,null,emailType),emailType.ToString());
			}
			Assert.AreEqual("6 payments of $50.00 at 0%.",PayPlans.GetTermsAndConditionsString(payPlan,null,null));
		}

		///<summary>S0-T: [ClinicNumCur] in an e-mail is the currently selected clinic, as in a program link (ProgramL), and 0 when none is
		///selected (clinics off).</summary>
		[TestMethod]
		public void EmailPreviewControl_ReplaceTemplateFields_ClinicNumCurIsTheSelectedClinic() {
			Patient pat=PatientT.CreatePatient(MethodBase.GetCurrentMethod().Name);
			Clinic clinic=ClinicT.CreateClinic("S0T e-mail clinic");
			Clinics.SetClinicNumT(clinic.ClinicNum);
			try {
				//The template's clinic (the last argument, for the office fields) is not the selected clinic; null gives the practice's office fields.
				Assert.AreEqual("Clinic "+clinic.ClinicNum+".",EmailPreviewControl.ReplaceTemplateFields("Clinic [ClinicNumCur].",pat,null,null));
			}
			finally {
				Clinics.SetClinicNumT(0);
			}
			Assert.AreEqual(0L,Clinics.ClinicNum,"No clinic is selected in this test process.");
			Assert.AreEqual("Clinic 0.",EmailPreviewControl.ReplaceTemplateFields("Clinic [ClinicNumCur].",pat,null,null));
		}
	}
}
