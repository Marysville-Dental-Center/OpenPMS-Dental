// The gallery of CH-RETRY (docs/specs/clearinghouse-followups.md, section 10; docs/port-notes/CH-RETRY.md): Claims to Send's Failed with Retry,
// Retry by Mail and Retry by Fax, as FitGallery draws it in its state "retry" (OpenPmsDental.FormClaimsHeld#retry): fictional failed claims, the
// first selected, its payer's fax channel taking claims, so Retry by Fax shows; the second sent again since. OPMS_CHRETRY_BEFORE=1 draws the
// window as main shows Failed (the send buttons disabled, main's line over the grid, no retry buttons) for the before picture.
// Gallery_ClaimRetryQuestions draws the questions Retry asks, when the payer cannot have the claim and when it may (the warning, No by default),
// as Windows' own message box shows them on this desktop (opt-in: OPMS_CHRETRY_QUESTIONS names the folder). Fictional names and numbers only;
// no database. CH-AUTO-5 (gallery G-CH-AUTO-5): OPMS_CHRETRY_CLASS=1 gives the rows and the questions their failure class and what they wait
// for (the payer refused one; one may be with the payer, looked for in the site's recent claims; a fourth row whose site is down); without it
// the pictures are as CH-RETRY approved them (the before pictures).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Eclaims;

namespace UiRefreshTests {
	///<summary>The gallery's preparation of Claims to Send's Failed with the retry buttons (FitGallery, after its sample content), and the
	///questions' pictures.</summary>
	[TestClass]
	public class ClaimRetryGallery {
		public const string WINDOW_HELD="OpenPmsDental.FormClaimsHeld";
		public const string STATE="retry";
		///<summary>"1": the before picture, Failed as main shows it.</summary>
		public const string VARIABLE_BEFORE="OPMS_CHRETRY_BEFORE";
		public const string VARIABLE_QUESTIONS="OPMS_CHRETRY_QUESTIONS";
		///<summary>"1": CH-AUTO-5's after pictures, the failure classes shown.</summary>
		public const string VARIABLE_CLASS="OPMS_CHRETRY_CLASS";
		///<summary>Claims to Send's Failed line on main (before CH-RETRY), for the before picture.</summary>
		private const string TextFailedInfoMain="A failed claim may have reached the payer's site part way: look for it there first. If it is not there, open the "
			+"claim (double-click) and press Send Again; it is then in Insurance Claims to send again or print. Sent again: the claim was sent again since.";
		private const string ReasonRefused="The payer's site refused the subscriber ID.";
		private const string ReasonPartWay="The payer's site stopped answering after the claim was submitted.";
		private const int IDNO=7;
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Static;

		public static void Prepare(Control root,string window,string state) {
			if(window!=WINDOW_HELD || state!=STATE) {
				return;
			}
			Form? form=root as Form ?? root.FindForm();
			if(form==null) {
				return;
			}
			bool isBefore=Environment.GetEnvironmentVariable(VARIABLE_BEFORE)=="1";
			OpenPmsDental.UI.ComboBox comboShow=(OpenPmsDental.UI.ComboBox)Get(form,"comboShow");
			comboShow.Items.Clear();
			comboShow.Items.Add("Held");
			comboShow.Items.Add("To mail");
			comboShow.Items.Add("Failed");
			comboShow.SelectedIndex=2;
			//The box's text at the body font at the scale, as LayoutManager scales it on a 150% screen (as HeldClaimsGallery).
			string textScale=Environment.GetEnvironmentVariable(FitGallery.VARIABLE_SCALE)??"";
			if(textScale.Trim()!="") {
				float scale=float.Parse(textScale.Trim(),CultureInfo.InvariantCulture);
				comboShow.Font=new Font(UiTheme.FontBody.FontFamily,UiTheme.FontBody.Size*scale,UiTheme.FontBody.Style);
			}
			Call(form,"FillInfo");
			DateTime dateTime=new DateTime(2026,12,11,9,15,0);
			List<HeldClaimRow> listRows=new List<HeldClaimRow> {
				new HeldClaimRow { DeliveryNum=41,ClaimNum=1041,PayerNum=3,DateCreated=dateTime,PatientName="Sample, Jordan",CarrierName="Example Mutual",
					ClaimIdentifier="EX1041",How="Electronic",State="Failed",Reason=ReasonRefused,HasFax=true,IsFaxOk=true },
				new HeldClaimRow { DeliveryNum=38,ClaimNum=1038,PayerNum=1,DateCreated=dateTime.AddDays(-2),PatientName="Example, Casey",
					CarrierName="Example Dental Plan",ClaimIdentifier="EX1038",How="Electronic",State=OpenPmsApiClaimDelivery.StateSentAgain,
					Reason="The payer's site did not answer." },
				new HeldClaimRow { DeliveryNum=36,ClaimNum=1036,PayerNum=1,DateCreated=dateTime.AddDays(-3),PatientName="Test, Riley",
					CarrierName="Example Dental Plan",ClaimIdentifier="EX1036",How="Electronic, Mail",State="Failed",Reason=ReasonPartWay },
			};
			if(IsClass()) {
				listRows[0].FailureClass=OpenPmsApiClaimsToSend.FailureClassPayerRefused;
				listRows[2].FailureClass=OpenPmsApiClaimsToSend.FailureClassMayBeWithPayer;
				listRows[2].WaitingFor=OpenPmsApiClaimsToSend.WaitingForRecentClaimsCheck;
				listRows.Add(new HeldClaimRow { DeliveryNum=35,ClaimNum=1035,PayerNum=2,DateCreated=dateTime.AddDays(-3).AddHours(2),
					PatientName="Sample, Avery",CarrierName="Example Benefit Co",ClaimIdentifier="EX1035",How="Electronic",State="Failed",
					Reason="The site answered 503.",FailureClass=OpenPmsApiClaimsToSend.FailureClassSiteDown,
					WaitingFor=OpenPmsApiClaimsToSend.WaitingForSite });
			}
			if(Environment.GetEnvironmentVariable(VARIABLE_CLASS)=="2") {//MAY-BE-WITH-PAYER: as the program makes its rows from what the API answers
				listRows=OpenPmsApiClaimsToSend.GetRows(new List<ClearinghouseDelivery> { MayBeWithPayerGallery.MakeDelivery("refused"),MayBeWithPayerGallery.MakeDelivery("Waiting"),
					MayBeWithPayerGallery.MakeDelivery("NotFound") },x => new Dictionary<long,string> { [2041]="Sample, Jordan",[2042]="Test, Riley",[2043]="Example, Casey" },x => new Dictionary<long,string> { [1041]="Example Mutual",[1042]="Example Dental Plan",[1043]="Example Mutual" });
			}
			Call(form,"FillGrid",listRows);
			((GridOD)Get(form,"gridMain")).SetSelected(0,true);
			Call(form,"SetFaxButton");
			if(isBefore) {
				//Main: Failed showed the send buttons, disabled, and no retry buttons.
				((Control)Get(form,"labelInfo")).Text=TextFailedInfoMain;
				((Control)Get(form,"panelRetry")).Visible=false;
				((Control)Get(form,"panelSend")).Visible=true;
				((Control)Get(form,"butSend")).Enabled=false;
				((Control)Get(form,"butSendMail")).Enabled=false;
				((Control)Get(form,"butSendFax")).Enabled=false;
			}
		}

		///<summary>The fictional deliveries the questions are asked about: the payer refused the claim (MayBeWithPayer false), or its site stopped
		///answering after the claim was submitted (true).</summary>
		public static ClearinghouseDelivery MakeDelivery(bool isMayBeWithPayer) {
			ClearinghouseDelivery clearinghouseDelivery=new ClearinghouseDelivery { DeliveryNum=isMayBeWithPayer ? 36 : 41,BatchNum=7,
				ClaimIdentifier=isMayBeWithPayer ? "EX1036" : "EX1041",ClaimNum=isMayBeWithPayer ? 1036 : 1041,PatNum=2041,PayerNum=3,State="Failed",
				MayBeWithPayer=isMayBeWithPayer };
			clearinghouseDelivery.Parts.Add(new ClearinghouseDeliveryPart { PartNum=1,Channel="Electronic",State="Failed",Contents=new List<string> { "Claim" },
				Attempts=isMayBeWithPayer ? 2 : 1,FailReason=isMayBeWithPayer ? ReasonPartWay : ReasonRefused,MayBeWithPayer=isMayBeWithPayer });
			if(IsClass()) {
				clearinghouseDelivery.Parts[0].FailureClass=isMayBeWithPayer ? OpenPmsApiClaimsToSend.FailureClassMayBeWithPayer
					: OpenPmsApiClaimsToSend.FailureClassPayerRefused;
				clearinghouseDelivery.Parts[0].WaitingFor=isMayBeWithPayer ? OpenPmsApiClaimsToSend.WaitingForRecentClaimsCheck : null;
			}
			if(isMayBeWithPayer) {
				clearinghouseDelivery.Parts.Add(new ClearinghouseDeliveryPart { PartNum=2,Channel="Mail",State="Held",Contents=new List<string> { "Images" } });
			}
			return clearinghouseDelivery;
		}

		[TestMethod]
		public void Gallery_ClaimRetryQuestions() {
			string? folder=Environment.GetEnvironmentVariable(VARIABLE_QUESTIONS);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_QUESTIONS+" names the folder for the retry questions (a desktop session is needed).");
			}
			Directory.CreateDirectory(folder!);
			Func<string,string> funcSame=x => x;
			foreach(bool isMayBeWithPayer in new[] { false,true }) {
				ClaimRetry claimRetry=OpenPmsApiClaimsToSend.GetRetry(MakeDelivery(isMayBeWithPayer),null)!;
				ClaimDeliveryGallery.Show(folder!,isMayBeWithPayer ? "question-retry-maybewithpayer" : "question-retry-notwithpayer","Retry",
					OpenPmsApiClaimsToSend.GetRetryQuestion(claimRetry,funcSame),MessageBoxButtons.YesNo,IDNO,
					claimRetry.IsWarning ? MessageBoxIcon.Warning : MessageBoxIcon.Question,
					claimRetry.IsWarning ? MessageBoxDefaultButton.Button2 : MessageBoxDefaultButton.Button1);
			}
		}

		private static bool IsClass() {
			return Environment.GetEnvironmentVariable(VARIABLE_CLASS)!=null;
		}

		private static object Get(Form form,string name) {
			FieldInfo fieldInfo=form.GetType().GetField(name,FLAGS) ?? throw new MissingFieldException(form.GetType().Name,name);
			return fieldInfo.GetValue(form) ?? throw new InvalidOperationException(name+" is null.");
		}

		private static void Call(Form form,string name,params object[] arrayArgs) {
			MethodInfo methodInfo=form.GetType().GetMethod(name,FLAGS) ?? throw new MissingMethodException(form.GetType().Name,name);
			methodInfo.Invoke(form,arrayArgs);
		}
	}
}
