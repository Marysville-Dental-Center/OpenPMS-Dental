// OS-EMAIL (docs/specs/od-service-jobs-api.md, section 6; owner, 2026-12-12): the gallery the owner reviews of the program's e-mail windows that
// changed when the e-mail area moved to the OpenPMS API. Built as the other galleries build windows (WindowBuilder: the designer's controls, no
// database), filled with fictional addresses (example.com) and drawn at 100% and 150%:
// - email-address-password and email-address-gmail: Edit Email Address with Password chosen (after: what the API says it holds, beside the box)
//   and with Gmail chosen (after: the API's "Signed in as").
// - email-addresses: Email Addresses' interval (after: the OpenPMS API checks the inboxes).
// - email-certificate: Register Certificate (after: the practice's key store at the API, the certificate kept for the saved address).
// - recall-skipped (after only): Patients Not E-mailed, the window the Recall and Confirmation Lists show of the patients skipped, with their
//   reasons, before sending.
// The before pictures are the after windows with the designer's earlier texts and sizes set back: nothing else of the windows changed.
// Setup > CRM's Email group (the unsubscribe page) is drawn by tests/OpenPmsApiTests/OsEmailCrmGallery.cs.
// Opt-in: OPMS_OSEMAIL_GALLERY names the folder. Files <before|after>/<name>-<100|150>.png. Fictional values only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api.Email;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class OsEmailGallery {
		public const string VARIABLE_FOLDER="OPMS_OSEMAIL_GALLERY";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		[TestMethod]
		public void Gallery_OsEmail_BeforeAndAfter() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the OS-EMAIL gallery.");
			}
			List<string> listFailed=new List<string>();
			int countPictures=0;
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				FitGallery.SetGalleryFont("program");
				Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");
				Thread.CurrentThread.CurrentUICulture=new CultureInfo("en-US");
				List<ScanType> listScanTypes=WindowBuilder.GetScanTypes();
				(string window,string name,bool hasBefore)[] arrayDraws={
					("OpenPmsDental.FormEmailAddressEdit","email-address-password",true),
					("OpenPmsDental.FormEmailAddressEdit","email-address-gmail",true),
					("OpenPmsDental.FormEmailAddresses","email-addresses",true),
					("OpenPmsDental.FormEmailCertRegister","email-certificate",true),
					("OpenPmsDental.FormEmailSkipped","recall-skipped",false),
				};
				foreach(bool isAfter in new[] { false,true }) {
					string folderSide=Path.Combine(folder,isAfter ? "after" : "before");
					Directory.CreateDirectory(folderSide);
					foreach(float scale in new[] { 1f,1.5f }) {
						foreach((string window,string name,bool hasBefore) in arrayDraws) {
							if(!isAfter && !hasBefore) {
								continue;
							}
							try {
								Draw(listScanTypes,window,name,isAfter,scale,Path.Combine(folderSide,name+"-"+(int)Math.Round(scale*100)+".png"));
								countPictures++;
							}
							catch(Exception ex) {
								listFailed.Add(name+" "+(isAfter ? "after" : "before")+" "+scale+": "+ex.GetType().Name+": "+ex.Message);
							}
						}
					}
				}
			},TimeSpan.FromMinutes(10));
			Assert.AreEqual(18,countPictures,"Not every picture was made: "+string.Join("; ",listFailed));
		}

		///<summary>The how-to's pictures (docs/how-to/set-up-email-through-the-openpms-api.md), at 100%. Opt-in: OPMS_UI_DOC_SCREENSHOTS names the
		///folder; files howto-email-address.png and howto-email-certificate.png.</summary>
		[TestMethod]
		public void HowToScreenshots_Email() {
			string folder=Environment.GetEnvironmentVariable("OPMS_UI_DOC_SCREENSHOTS");
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: OPMS_UI_DOC_SCREENSHOTS names the folder for the how-to screenshots.");
			}
			Directory.CreateDirectory(folder);
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				FitGallery.SetGalleryFont("program");
				Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");
				Thread.CurrentThread.CurrentUICulture=new CultureInfo("en-US");
				List<ScanType> listScanTypes=WindowBuilder.GetScanTypes();
				Draw(listScanTypes,"OpenPmsDental.FormEmailAddressEdit","email-address-gmail",true,1f,Path.Combine(folder,"howto-email-address.png"));
				Draw(listScanTypes,"OpenPmsDental.FormEmailCertRegister","email-certificate",true,1f,Path.Combine(folder,"howto-email-certificate.png"));
			},TimeSpan.FromMinutes(5));
		}

		private static void Draw(List<ScanType> listScanTypes,string window,string name,bool isAfter,float scale,string path) {
			ScanType scanType=listScanTypes.FirstOrDefault(x => x.WindowKey==window) ?? throw new InvalidOperationException(window+" is not a scanned type");
			using BuiltWindow builtWindow=WindowBuilder.Build(scanType);
			Control root=builtWindow.Root;
			if(root is FormODBase formODBase && formODBase.PanelClient!=null) {
				root=formODBase.PanelClient;
			}
			if(scale!=1f) {
				builtWindow.LayOutAt(scale);
			}
			FitGallery.SettleAfterHandles(builtWindow);
			//Filled before the fonts are scaled as Windows does: Edit Email Address's box is laid out through LayoutManager, which sets the
			//moved controls' fonts at the harness's 96 dpi size.
			Fill(builtWindow.Form,root,name,isAfter,scale);
			if(scale!=1f) {
				GridStyleGallery.ScaleFontsAsWindowsDoes(root,scale);
			}
			DesignSheetWindows.CreateHandles(root);
			DocScreenshots.Settle();
			using Bitmap bitmap=DesignSheetWindows.Capture(root,Rectangle.Empty);
			bitmap.Save(path,ImageFormat.Png);
		}

		private static void Fill(Form form,Control root,string name,bool isAfter,float scale) {
			switch(name) {
				case "email-address-password":
				case "email-address-gmail":
					FillAddress(form,root,name=="email-address-gmail",isAfter,scale);
					break;
				case "email-addresses":
					Find(root,"textInboxCheckInterval").Text="5";
					if(!isAfter) {
						Find(root,"labelInboxCheckInterval").Text="Inbox Receive Interval";
					}
					break;
				case "email-certificate":
					Find(root,"textEmailAddress").Text="direct@direct.example.com";
					Find(root,"textCertFilePath").Text=@"C:\Certificates\direct-example.pfx";
					Find(root,"textInStore").Text="direct@direct.example.com, signing and encryption, for the address, valid until 2027-11-30, "
						+"thumbprint 3F2A9C0D5B7E4A1C8D6F0B2E9A4C7D1E5F3B8A20";
					if(!isAfter) {
						Find(root,"labelExplanation").Text="Import the certificate your Direct provider (HISP) issued for this address: its .pfx or .p12 file "
							+"and password. It goes into this computer's Direct certificate store (NHINDPrivate) with its private key, which cannot be exported "
							+"again. It signs email and Direct messages sent from this address and decrypts the Direct messages it receives, on each computer it "
							+"is imported on. Importing needs a Windows administrator (Run as administrator).";
						Find(root,"labelAddressNote").Text="The certificate is stored for this user name as typed in Edit Email Address. Sending from the "
							+"address uses it once Edit Email Address is saved with this user name.";
						Find(root,"labelInStore").Text="On this computer now";
						Find(root,"labelAnchorExplanation").Text="Direct messages are trusted when the sender's certificate was issued under a trust anchor of "
							+"this computer. Your provider gives you its anchor as a public certificate file.";
					}
					break;
				case "recall-skipped":
					List<EmailRecipientSkipped> listSkipped=new List<EmailRecipientSkipped> {
						new EmailRecipientSkipped { PatNum=1201,Address="jane@example.com",Name="Jane Example",Reason=EmailRecipients.ReasonOptedOut },
						new EmailRecipientSkipped { PatNum=1410,Address="sam.sample@example.com",Name="Sam Sample",Reason=EmailRecipients.ReasonDoNotContact },
					};
					//As its Load fills it (the window is built from its designer, without Load).
					Find(root,"labelIntro").Text=EmailRecipients.GetSkippedIntro(EmailSkippedWhen.BeforeSending,listSkipped.Count);
					OpenPmsDental.UI.GridOD gridOD=(OpenPmsDental.UI.GridOD)Find(root,"gridMain");
					gridOD.BeginUpdate();
					gridOD.Columns.Clear();
					gridOD.Columns.Add(new OpenPmsDental.UI.GridColumn("Patient",170));
					gridOD.Columns.Add(new OpenPmsDental.UI.GridColumn("Reason",290){ IsWidthDynamic=true });
					gridOD.Columns.Add(new OpenPmsDental.UI.GridColumn("List",100));
					gridOD.ListGridRows.Clear();
					foreach(EmailRecipientSkipped skipped in listSkipped) {
						gridOD.ListGridRows.Add(new OpenPmsDental.UI.GridRow(EmailRecipients.GetSkippedCells(skipped,"Recall")));
					}
					gridOD.EndUpdate();
					break;
			}
		}

		///<summary>Edit Email Address for office@example.com, with Password (a password stored) or Gmail (signed in) chosen and all three choices
		///shown, laid out as Load lays out the box. Before: the password's panel as the designer had it (no state) and Gmail's "Authorized as".</summary>
		private static void FillAddress(Form form,Control root,bool isGmail,bool isAfter,float scale) {
			Find(root,"textUsername").Text="office@example.com";
			Find(root,"textSender").Text="office@example.com";
			Find(root,"textSMTPserver").Text=isGmail ? "smtp.gmail.com" : "smtp.example.com";
			Find(root,"textPort").Text=isGmail ? "0" : "587";
			Find(root,"textSMTPserverIncoming").Text=isGmail ? "pop.gmail.com" : "pop.example.com";
			Find(root,"textPortIncoming").Text=isGmail ? "0" : "995";
			((RadioButton)Find(root,"radioPassword")).Checked=!isGmail;
			((RadioButton)Find(root,"radioGmail")).Checked=isGmail;
			Find(root,"panelPassword").Visible=!isGmail;
			Find(root,"butAuthGoogle").Text="Re-authorize...";//signed in, as the window says it then
			Find(root,"groupGmail").Visible=isGmail;
			Find(root,"groupMicrosoft").Visible=false;
			Control labelPasswordStatus=Find(root,"labelPasswordStatus");
			if(isAfter) {
				labelPasswordStatus.Text=EmailCredentialText.GetPasswordText(new OpenPmsDentalBusiness.Api.EmailAddress { CredentialState="Stored" });
				Find(root,"labelGmailStatus").Text=EmailCredentialText.GetSignInText(new OpenPmsDentalBusiness.Api.EmailAddress { CredentialState="Stored",
					SignedInAs="office@example.com" });
			}
			else {
				labelPasswordStatus.Visible=false;
				Control panelPassword=Find(root,"panelPassword");
				panelPassword.Width=(int)Math.Round(258*scale);
				Find(root,"labelGmailStatus").Text="Authorized as office@example.com";
			}
			Type type=form.GetType();
			type.GetField("_isRadioGmailShown",FLAGS)!.SetValue(form,true);
			type.GetField("_isRadioMicrosoftShown",FLAGS)!.SetValue(form,true);
			(type.GetMethod("LayoutAuthentication",FLAGS) ?? throw new MissingMethodException("FormEmailAddressEdit","LayoutAuthentication")).Invoke(form,null);
		}

		private static Control Find(Control root,string name) {
			return ClickToCallGallery.FindByName(root,name)??throw new InvalidOperationException(name+" not found");
		}
	}
}
