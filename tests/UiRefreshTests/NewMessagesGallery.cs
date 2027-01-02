// The pictures of the questions and messages that are new with the reads and saves through the OpenPMS API (docs/release-notes/next.md, "What changes for everybody") and stand in no other gallery, at 100% and 150%. Opt-in:
// OPMS_NEW_MESSAGES_GALLERY names the folder. Synthetic data only. A text that its window puts together itself is written here once more; TheTexts_AreThePrograms finds each part of it in the program.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using ImagingCapture.Recovery;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDentalBusiness.Api.InsuranceSetup;
using OpenPmsDentalBusiness.Api.ProgramLinks;
using UiRefreshTests.Scan;
using UiRefreshTests.TextFit;

namespace UiRefreshTests {
	[TestClass]
	public class NewMessagesGallery {
		public const string VARIABLE_FOLDER="OPMS_NEW_MESSAGES_GALLERY";
		///<summary>Draws only the messages whose names begin so.</summary>
		private const string VARIABLE_ONLY="OPMS_NEW_MESSAGES_ONLY";

		private sealed class Box {
			public string Name="";
			public string Text="";
			public MessageBoxButtons Buttons;
			///<summary>The program's file that puts the text together, and its parts as they stand there; "" for a text that the program gives.</summary>
			public string Source="";
			public string[] Parts=Array.Empty<string>();
			///<summary>The buttons' own words; null for the usual ones.</summary>
			public string[]? Labels;
		}

		private static Box Given(string name,string text,MessageBoxButtons buttons=MessageBoxButtons.OK) {
			return new Box { Name=name,Text=text,Buttons=buttons };
		}

		///<summary>format: the text with {0}, {1}... for the parts.</summary>
		private static Box Written(string name,MessageBoxButtons buttons,string source,string format,params string[] arrayParts) {
			return new Box { Name=name,Text=string.Format(CultureInfo.InvariantCulture,format,arrayParts),Buttons=buttons,Source=source,Parts=arrayParts };
		}

		private static List<Box> MakeBoxes() {
			const long userNum=5;
			ImageNotInChart image(bool isWaiting) => new ImageNotInChart("",101,new DateTime(2026,3,4,9,15,0),isWaiting,userNum);
			ImagesNotInChartText imagesNotInChartText=new ImagesNotInChartText(new List<ImageNotInChart> { image(true),image(true),image(false) },userNum);
			List<ProblemAccountsItem> listSentBefore=new List<ProblemAccountsItem> { new ProblemAccountsItem { PatNum=101,SentAt=new DateTimeOffset(2026,3,4,9,15,0,TimeSpan.FromHours(-8)) },
				new ProblemAccountsItem { PatNum=102,SentAt=new DateTimeOffset(2026,3,4,9,15,0,TimeSpan.FromHours(-8)),IsUnsettled=true } };
			Box boxStart=Written("1-start-server-away",MessageBoxButtons.YesNoCancel,"OpenPmsDental/Logic/StartAgainL.cs",ApiException.GetNotAvailableText()+"\r\n\r\n{0}",
				"This computer has a copy of your schedule, for reading only.");
			boxStart.Labels=new[] { StartAgainL.TextRetry,ScheduleCopyTexts.GetButton(new DateTime(2026,3,4,7,15,0),new DateTime(2026,3,4)),StartAgainL.TextClose };
			return new List<Box> {
				//The server does not answer, or its answer was lost
				Given("1-server-away",ApiException.GetNotAvailableText()),
				Given("1-start-server-away-without-copy",ApiException.GetNotAvailableText(),MessageBoxButtons.RetryCancel),
				boxStart,
				Given("2-may-have-been-saved",ApiException.GetInDoubtText("")),
				Given("2-email-may-have-been-sent",ApiException.GetInDoubtText("sendEmailMessage")),
				Given("2-claim-may-have-been-sent",ApiException.GetInDoubtText("sendClaims")),
				Written("3-clocked-in-while-away",MessageBoxButtons.OK,"WpfControlsOD/Logic/PunchL.cs","{0} 8:02 AM. {1}","Clocked in at","It is recorded when the connection is back."),
				Written("3-clock-in-again",MessageBoxButtons.YesNo,"WpfControlsOD/Logic/PunchL.cs","{0} {1}. {2}","The last known status is","Working","Clock in anyway?"),
				Given("4-images-wait-sign-out",imagesNotInChartText.GetSignOut(),MessageBoxButtons.YesNo),
				Given("4-images-wait-sign-in",imagesNotInChartText.GetSignIn()),
				Written("5-commlog-kept",MessageBoxButtons.YesNo,"WpfControlsOD/Logic/CommlogL.cs","{0}\r\nSampleton, Alex, 3/4/2026 5:31 PM\r\n\r\n{1}",
					"A commlog could not be saved when the program closed, and was kept on this computer:","Open it now, to save it?"),
				//Somebody else changed the same
				Given("6-somebody-else-is-saving",ApiException.GetBusyText()),
				Given("6-changed-elsewhere",ApiPreconditionFailedException.GetUserMessage("appointment")),
				Given("6-appointment-moved-elsewhere",AppointmentSaves.TextMovedElsewhere),
				Given("6-plan-changed-elsewhere",InsPlanEditCalls.TextChanged),
				Written("6-claim-deleted-elsewhere",MessageBoxButtons.OK,"OpenPmsDental/Forms/FormClaimEdit.ClaimsMove.cs","{0}",
					"Somebody else deleted this claim while this window was open. Nothing was saved, and the window closes."),
				Given("7-same-setting-changed",PrefEdits.GetConflictQuestion(new List<string> { "Inactive minutes","Default Billing Type" }),MessageBoxButtons.YesNo),
				Written("8-deposit-payments-taken",MessageBoxButtons.OK,"OpenPmsDental/Forms/FormDepositEdit.Routed.cs","{0}\r\n3/4/2026, Sampleton, Alex, 250.00\r\n\r\n{1}",
					"The deposit was not saved. These payments are on another deposit already:","They have another color in the list. Click Refresh, then Save."),
				//Before something is done twice, or can't be brought back
				Written("9-badge-taken-away",MessageBoxButtons.YesNo,"WpfControlsOD/Frms/FrmBadgeEdit.xaml.cs","{0} Sam?","The number of a badge is not shown here, and none was entered. Take the badge away from"),
				Given("10-same-amount-again",CardSameAmountL.GetText(),MessageBoxButtons.YesNo),
				Given("10-form-may-be-paid",CardWaitL.GetPageMayBePaidText(),MessageBoxButtons.YesNo),
				Written("10-close-payment-form",MessageBoxButtons.YesNoCancel,"OpenPmsDental/Logic/CardWaitL.cs","{0}\r\n\r\n{1}\r\n{2}\r\n{3}","The payment form closes. What if it was paid just now?",
					"Yes: the payment is entered, and an alert says so.","No: it is voided, and an alert says so.","Cancel: the form stays open."),
				Given("11-placed-with-transworld-before",ProgramLinkRules.GetSentBeforeText(listSentBefore,x => x==101 ? "Sampleton, Alex" : "Placeholder, Morgan",3),MessageBoxButtons.YesNoCancel),
				Written("12-delete-patient",MessageBoxButtons.OKCancel,"OpenPmsDental/Main Modules/ControlFamily.cs","{0}","Delete Patient?"),
				Written("12-delete-patient-first",MessageBoxButtons.OK,"OpenPmsDental/Main Modules/ControlFamily.cs","{0}\r\nAppointments\r\nImages: 4","You cannot delete this patient without first deleting the following data:"),
				//Prescription monitoring: each question is kept on the state's record
				Written("14-monitoring-no-answer",MessageBoxButtons.OK,"OpenPmsDentalBusiness/Api/Clinical/PdmpCalls.cs","{0}",
					"No answer came. The state's service may have been asked already, and each question is kept on its record. Ask again only if you need the report."),
				Written("14-monitoring-certificate",MessageBoxButtons.OK,"OpenPmsDentalBusiness/Api/Clinical/PdmpCalls.cs","{0}",
					"The client certificate is in a computer's own certificate store, where the server can't use it. Import it in Setup > Program Links > Bamboo, Client Certificate."),
				//Not there yet
				Given("13-measures-not-yet",FormEhrMeasureCalc.TEXT_NOT_THROUGH_API),
				//Once, when a connection to Canada's claim networks is switched on
				Given("13-canada-ask-your-network",OpenPmsDentalBusiness.Eclaims.CdaCertification.TextNotCertified),
				//Why nothing was sent to Canada's networks, and the number that was typed wrongly
				Given("13-canada-no-software-number",OpenPmsDentalBusiness.Eclaims.CdaCertification.TextNoSoftwareNumber),
				Given("13-canada-software-number-invalid",OpenPmsDentalBusiness.Eclaims.CdaCertification.TextSoftwareNumberInvalid),
				Given("13-canada-itrans-1",OpenPmsDentalBusiness.Eclaims.CdaCertification.TextItransRetired),
				Given("13-canada-server-does-not-take-them",OpenPmsDentalBusiness.ClaimsLegacySetting.TextCanadaNotSent),
				Given("13-canada-region",OpenPmsDentalBusiness.ClaimsLegacySetting.TextCanadaRegion) };
		}

		private static List<Box> MakeBoxesInEnglish() {
			CultureInfo cultureInfo=Thread.CurrentThread.CurrentCulture;
			Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US",false);
			try {
				return MakeBoxes();
			}
			finally {
				Thread.CurrentThread.CurrentCulture=cultureInfo;
			}
		}

		///<summary>So that no picture shows words that the program does not say any more.</summary>
		[TestMethod]
		public void TheTexts_AreThePrograms() {
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				List<Box> listBoxes=MakeBoxesInEnglish();
				Assert.AreEqual(listBoxes.Count,listBoxes.Select(x => x.Name).Distinct().Count());
				List<string> listMissing=new List<string>();
				foreach(Box box in listBoxes) {
					Assert.AreNotEqual("",box.Text.Trim(),box.Name);
					if(box.Source=="") {
						continue;
					}
					string source=File.ReadAllText(Path.Combine(RepoPaths.Root(),box.Source.Replace('/',Path.DirectorySeparatorChar)));
					listMissing.AddRange(box.Parts.Where(x => !source.Contains("\""+x+"\"",StringComparison.Ordinal)).Select(x => box.Name+": "+x));
				}
				Assert.AreEqual("",string.Join("\r\n",listMissing));
			});
		}

		[TestMethod]
		public void Gallery_NewMessages_At100And150() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER)??"";
			if(folder=="") {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder.");
			}
			Directory.CreateDirectory(folder);
			int countBoxes=0;
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				List<Box> listBoxes=MakeBoxesInEnglish().Where(x => x.Name.StartsWith(Environment.GetEnvironmentVariable(VARIABLE_ONLY)??"",StringComparison.Ordinal)).ToList();
				countBoxes=listBoxes.Count;
				foreach(float scale in new[] { 1f,1.5f }) {
					FitGallery.SetGalleryFont("program");
					PlainLookCopy.SetFrameScaleForTest(typeof(UiMessageBox).Assembly,scale);
					try {
						foreach(Box box in listBoxes) {
							using FormUiMessageBox formUiMessageBox=new FormUiMessageBox(new UiMessageBoxRequest(box.Text,"",box.Buttons,MessageBoxIcon.None,MessageBoxDefaultButton.Button1,box.Labels));
							using System.Drawing.Bitmap bitmap=ThemedMessageBoxGallery.Draw(formUiMessageBox);
							bitmap.Save(Path.Combine(folder,box.Name+"-"+(int)Math.Round(scale*100)+".png"),System.Drawing.Imaging.ImageFormat.Png);
						}
					}
					finally {
						PlainLookCopy.SetFrameScaleForTest(typeof(UiMessageBox).Assembly,0);
						UiTheme.SetFontForTest(null);
						DefaultFontOverride.Set(TextFitFontOption.Today,1f);
					}
				}
			},TimeSpan.FromMinutes(5));
			Assert.AreEqual(2*countBoxes,Directory.GetFiles(folder,"*.png").Length);
		}
	}
}
