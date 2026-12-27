// The gallery of MAY-BE-WITH-PAYER (docs/port-notes/MAY-BE-WITH-PAYER.md): the Account's list, Edit Claim opened on this run's scratch database and filled as the window fills it, each at
// 100% and 150%, and the questions. The deliveries are what the API answers, read by the program's own GetState, so this file drawn with the code before the change makes the before
// pictures: OPMS_MAYBEPAYER_GALLERY names the folder, one for before and one for after. Claims to Send is drawn by FitGallery with ClaimRetryGallery's rows (OPMS_CHRETRY_CLASS=2). Fictional data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Eclaims;
using UiRefreshTests.Scan;
using UiRefreshTests.TextFit;
using Claim=OpenPmsDentalBusiness.Claim;

namespace UiRefreshTests {
	[TestClass]
	public class MayBeWithPayerGallery {
		public const string VARIABLE_FOLDER="OPMS_MAYBEPAYER_GALLERY";
		public const string VARIABLE_NOBODY_KNOWS="OPMS_NOBODYKNOWS_GALLERY";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;
		private const string REASON="The payer's site stopped answering after the claim was submitted.";
		private const int IDNO=7;

		///<summary>What the API answers for a claim that may be with the payer. check: Waiting (looked for), NotFound (the looks are over); "refused": the payer refused the claim.</summary>
		internal static ClearinghouseDelivery MakeDelivery(string check) {
			DateTimeOffset dateTimeSent=new DateTimeOffset(new DateTime(2026,12,21,10,30,0));//this computer's time, as it is shown
			long num=check=="refused" ? 41 : check=="Waiting" ? 42 : 43;
			bool isPayer=check!="refused";
			ClearinghouseDelivery clearinghouseDelivery=new ClearinghouseDelivery { DeliveryNum=num,BatchNum=7,ClaimIdentifier="EX10"+num,ClaimNum=1000+num,PatNum=2000+num,PayerNum=3,State="Failed",
				MayBeWithPayer=isPayer,DateTimeCreated=dateTimeSent };
			ClearinghouseDeliveryPart clearinghouseDeliveryPart=new ClearinghouseDeliveryPart { PartNum=1,Channel="Electronic",State="Failed",Contents=new List<string> { "Claim" },Attempts=1,
				MayBeWithPayer=isPayer,DateTimeSent=dateTimeSent,FailReason=isPayer ? REASON : "The payer's site refused the subscriber ID.",
				FailureClass=isPayer ? "MayBeWithPayer" : "PayerRefused",WaitingFor=check=="Waiting" ? "RecentClaimsCheck" : null };
			if(isPayer) {
				clearinghouseDeliveryPart.RecentClaimsCheck=new ClearinghouseRecentClaimsCheck { State=check,DateTimeDue=dateTimeSent.AddDays(check=="Waiting" ? 1 : 3),
					DateTimeChecked=check=="Waiting" ? (DateTimeOffset?)null : dateTimeSent.AddDays(3) };
			}
			clearinghouseDelivery.Parts.Add(clearinghouseDeliveryPart);
			return clearinghouseDelivery;
		}

		[TestMethod]
		public void Gallery_Account_And_EditClaim() {
			string folder=Begin();
			List<string> listFailed=new List<string>();
			List<string> listSaved=new List<string>();
			string dbName=DocScreenshotDb.NewName();
			bool isUnitTestBefore=ODBuild.IsUnitTest;
			CultureInfo cultureInfo=(CultureInfo)new CultureInfo("en-US",false).Clone();
			cultureInfo.DateTimeFormat.ShortDatePattern="MM/dd/yyyy";
			CultureInfo? cultureInfoDefaultBefore=CultureInfo.DefaultThreadCurrentCulture;
			CultureInfo.DefaultThreadCurrentCulture=cultureInfo;
			try {
				StaRunner.Run(() => {
					ODBuild.IsUnitTest=true;
					Thread.CurrentThread.CurrentCulture=cultureInfo;
					Thread.CurrentThread.CurrentUICulture=cultureInfo;
					DocScreenshotDb.Create(dbName);
					long patNum=DocSampleData.Insert().PatNumSelected;
					FormOpenDental.PatNumCur=patNum;
					Prefs.UpdateBool(PrefName.AccountShowPaymentNums,true);
					List<(string name,string status,string check,long claimNum)> listClaims=new List<(string,string,string,long)>();
					foreach((string name,string status,string check) in new[] { ("looked-for","S","Waiting"),("looked-for-set-back","W","Waiting"),("not-found","S","NotFound"),
						("not-found-set-back","W","NotFound") })
					{
						listClaims.Add((name,status,check,AccountClaimDeliveryGallery.InsertClaim(patNum,status)));
					}
					Dictionary<long,ClaimDeliveryState> dictStates=listClaims.ToDictionary(x => x.claimNum,x => OpenPmsApiClaimDelivery.GetState(MakeDelivery(x.check)));
					DesignSheetWindows.IsPrintingWithoutChildren=true;
					try {
						DesignSheetWindows.IsGridPaintedAtDpi=true;//at 150% the grids' and the tabs' text as large as Windows draws it
						DesignSheetWindows.IsTabControlPaintedAtDpi=true;
						foreach(int percent in new[] { 100,150 }) {
							DesignSheetWindows.PaintDpiScale=percent/100f;
							DocScreenshots.Save(folder,"1-account-"+percent,listSaved,listFailed,() => DocScreenshots.DrawModule(EnumModuleType.Account,new ControlAccount(),control => {
								((ControlAccount)control).InitializeOnStartup();
								((ControlAccount)control).ModuleSelected(patNum);
								AccountClaimDeliveryGallery.Apply((ControlAccount)control,patNum,dictStates);
							},percent/100f));
							foreach((string name,string status,string check,long claimNum) in listClaims.Where(x => x.name=="looked-for" || x.name=="not-found-set-back")) {
								DocScreenshots.Save(folder,"2-edit-claim-"+name+"-"+percent,listSaved,listFailed,() => {
									FormClaimEdit formClaimEdit=new FormClaimEdit(Claims.GetClaim(claimNum),Patients.GetPat(patNum),Patients.GetFamily(patNum));
									return DocScreenshots.DrawDialog(formClaimEdit,form => {
										if(percent!=100) {
											LayOutAt(form,percent/100f);
											typeof(FormClaimEdit).GetMethod("FillGrids",FLAGS)!.Invoke(form,new object[] { false });//their rows and columns at the scale
										}
										typeof(FormClaimEdit).GetMethod("Delivery_Show",FLAGS)!.Invoke(form,new object[] { dictStates[claimNum] });
									});
								});
							}
						}
					}
					finally {
						DesignSheetWindows.IsPrintingWithoutChildren=false;
						DesignSheetWindows.IsTabControlPaintedAtDpi=false;
						DesignSheetWindows.IsGridPaintedAtDpi=false;
						DesignSheetWindows.PaintDpiScale=1f;
					}
				},TimeSpan.FromMinutes(15));
			}
			finally {
				ODBuild.IsUnitTest=isUnitTestBefore;
				CultureInfo.DefaultThreadCurrentCulture=cultureInfoDefaultBefore;
				FormOpenDental.PatNumCur=0;
				DocScreenshotDb.Drop(dbName);
				DocScreenshotDb.RestoreNoDatabaseGuard();
			}
			Assert.AreEqual(0,listFailed.Count,string.Join("; ",listFailed));
			Assert.AreEqual(6,listSaved.Count);
		}

		///<summary>The window as on a screen of that scale, as PredetDoubtGallery lays it out.</summary>
		internal static void LayOutAt(FormODBase formODBase,float scale) {
			LayoutManagerForms layoutManager=formODBase.GetLayoutManager();
			layoutManager.SetScaleMS(scale);
			System.Drawing.Size sizeClient=new System.Drawing.Size(layoutManager.Scale(layoutManager.SizeClientOriginal.Width),layoutManager.Scale(layoutManager.SizeClientOriginal.Height));
			formODBase.Size=sizeClient+new System.Drawing.Size(layoutManager.Scale(16),layoutManager.Scale(8)+layoutManager.GetHeightTitleBar());
			layoutManager.LayoutFormBoundsAndFonts(formODBase);
			formODBase.PanelClient.Size=sizeClient;//whole, also where the window is larger than this computer's screen
			layoutManager.LayoutControlBoundsAndFonts(formODBase.PanelClient);
			GridStyleGallery.ScaleFontsAsWindowsDoes(formODBase.PanelClient,scale);
			ScaleComboBoxes(formODBase.PanelClient,scale);
		}

		///<summary>The program's drop-downs have their own font of the program's zoom, which Windows draws at the screen's dpi; those in a group box have the group box's, scaled above.</summary>
		private static void ScaleComboBoxes(Control control,float scale) {
			foreach(Control child in control.Controls) {
				if(child is OpenPmsDental.UI.ComboBox && child.Font.Size<UiTheme.FontBody.Size*scale-0.5f) {
					child.Font=new System.Drawing.Font(child.Font.FontFamily,child.Font.Size*scale,child.Font.Style);
				}
				ScaleComboBoxes(child,scale);
			}
		}

		///<summary>Claims to Send's Failed, which FitGallery draws (ClaimRetryGallery's rows, OPMS_CHRETRY_CLASS=2), with its grid's text as large as Windows draws it.</summary>
		[TestMethod]
		public void Gallery_ClaimsToSend() {
			string folder=Begin();
			foreach(int percent in new[] { 100,150 }) {
				string folderFit=Path.Combine(Path.GetTempPath(),"maybepayer-"+Guid.NewGuid().ToString("N"));
				Dictionary<string,string?> dictVariables=new Dictionary<string,string?> { [FitGallery.VARIABLE_FOLDER]=folderFit,[FitGallery.VARIABLE_WINDOWS]=ClaimRetryGallery.WINDOW_HELD+"#"+ClaimRetryGallery.STATE,
					[ClaimRetryGallery.VARIABLE_CLASS]="2",[FitGallery.VARIABLE_FONT]="program",[FitGallery.VARIABLE_FRAME]="1",["OPMS_UI_FIT_GALLERY_VISUAL_STYLES"]="1",
					[FitGallery.VARIABLE_SCALE]=percent==100 ? null : "1.5" };
				Dictionary<string,string?> dictBefore=dictVariables.Keys.ToDictionary(x => x,x => Environment.GetEnvironmentVariable(x));
				try {
					foreach(KeyValuePair<string,string?> keyValuePair in dictVariables) {
						Environment.SetEnvironmentVariable(keyValuePair.Key,keyValuePair.Value);
					}
					DesignSheetWindows.IsGridPaintedAtDpi=true;//FitGallery takes it back after its windows
					new FitGallery().Gallery_SliceWindows_InTheNewFont();
					File.Copy(Directory.GetFiles(folderFit,"*.png").Single(),Path.Combine(folder,"3-claims-to-send-"+percent+".png"),overwrite:true);
				}
				finally {
					DesignSheetWindows.IsGridPaintedAtDpi=false;
					foreach(KeyValuePair<string,string?> keyValuePair in dictBefore) {
						Environment.SetEnvironmentVariable(keyValuePair.Key,keyValuePair.Value);
					}
					if(Directory.Exists(folderFit)) {
						Directory.Delete(folderFit,recursive:true);//this test's own temporary folder
					}
				}
			}
		}

		[TestMethod]
		public void Gallery_Questions() {
			string folder=Begin();
			Func<string,string> funcSame=x => x;
			MethodInfo? methodIsWarned=typeof(OpenPmsApiClaimDelivery).GetMethod("IsWarned",FLAGS);//null: the code before the change
			MessageBoxIcon messageBoxIcon=methodIsWarned==null ? MessageBoxIcon.None : MessageBoxIcon.Warning;
			MessageBoxDefaultButton messageBoxDefaultButton=methodIsWarned==null ? MessageBoxDefaultButton.Button1 : MessageBoxDefaultButton.Button2;
			foreach((string check,string name) in new[] { ("Waiting","looked-for"),("NotFound","not-found") }) {
				ClaimDeliveryState claimDeliveryState=OpenPmsApiClaimDelivery.GetState(MakeDelivery(check));
				ClaimDeliveryGallery.Show(folder,"4-send-now-"+name,"Send Now",OpenPmsApiClaimDelivery.GetSendNowQuestion(claimDeliveryState,funcSame),MessageBoxButtons.YesNo,IDNO,messageBoxIcon,
					messageBoxDefaultButton);
				ClaimRetry claimRetry=OpenPmsApiClaimsToSend.GetRetry(MakeDelivery(check),null)!;
				ClaimDeliveryGallery.Show(folder,"5-retry-"+name,"Retry",OpenPmsApiClaimsToSend.GetRetryQuestion(claimRetry,funcSame),MessageBoxButtons.YesNo,IDNO,
					claimRetry.IsWarning ? MessageBoxIcon.Warning : MessageBoxIcon.Question,claimRetry.IsWarning ? MessageBoxDefaultButton.Button2 : MessageBoxDefaultButton.Button1);
			}
			if(methodIsWarned==null) {
				return;//Edit Claim's Send and a batch asked nothing
			}
			ClaimDeliveryGallery.Show(folder,"6-edit-claim-send","Delivery",OpenPmsApiClaimDelivery.GetQuestionText(
				OpenPmsApiClaimDelivery.GetResendQuestion(OpenPmsApiClaimDelivery.GetState(MakeDelivery("NotFound")))!,funcSame),MessageBoxButtons.YesNo,IDNO,messageBoxIcon,messageBoxDefaultButton);
			List<(long,ClaimDeliveryState)> listWarned=new List<(long,ClaimDeliveryState)> { (1,OpenPmsApiClaimDelivery.GetState(MakeDelivery("Waiting"))),
				(2,OpenPmsApiClaimDelivery.GetState(MakeDelivery("NotFound"))) };
			Func<long,string> funcGetClaimText=x => x==1 ? "Sample, Jordan, 12/21/2026, Example Mutual" : "Test, Riley, 12/18/2026, Example Dental Plan";
			string question=(string)typeof(OpenPmsApiClaimDelivery).GetMethod("GetWarnedQuestion",FLAGS)!.Invoke(null,new object[] { listWarned,"",funcGetClaimText,funcSame,true })!;
			ClaimDeliveryGallery.Show(folder,"7-insurance-claims-send-or-print","Send",question,MessageBoxButtons.YesNo,IDNO,messageBoxIcon,messageBoxDefaultButton);
		}

		///<summary>The API's own question, once it serves it: a warning with its words on the buttons.</summary>
		[TestMethod]
		public void Gallery_TheApisQuestion() {
			string folder=Begin();
			if(typeof(UiMessageBox).GetMethod("ShowLabels")==null) {
				return;//the code before the change
			}
			ClaimDeliveryGallery.Show(folder,"8-the-apis-question","Send","These claims may be with the payer:\r\nJordan Sample, 12/21/2026, Example Mutual (looked for until 12/24/2026)\r\n\r\n"
				+"Ask the payer before you send them again.",MessageBoxButtons.YesNo,IDNO,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2,
				arrayLabels:new[] { "Send them anyway: the payer does not have them","Don't send them now" });
		}

		///<summary>LEGACY-SEND's boxes for claims of which nobody knows whether they went: after the send (a clearinghouse, Canada) and before the next one. The texts are the program's own,
		///the question from two waiting claims of the scratch database; drawn with the code before a change, they are the before pictures.</summary>
		[TestMethod]
		public void Gallery_NobodyKnows() {
			string folder=Begin(VARIABLE_NOBODY_KNOWS);
			string dbName=DocScreenshotDb.NewName();
			string error="The operation has timed out.";
			List<(string name,string text,MessageBoxButtons buttons,MessageBoxIcon icon,MessageBoxDefaultButton defaultButton)> listBoxes
				=new List<(string,string,MessageBoxButtons,MessageBoxIcon,MessageBoxDefaultButton)> {
				("1-after-the-send",UnconfirmedSends.GetMessage(2,error,"batch 214, Example Clearinghouse"),MessageBoxButtons.OK,MessageBoxIcon.None,MessageBoxDefaultButton.Button1),
				("2-after-the-send-canada",(string)typeof(Canadian).GetMethod("GetUnconfirmedMessage",FLAGS)!.Invoke(null,new object[] { "No answer came within 120 seconds." })!,
					MessageBoxButtons.OK,MessageBoxIcon.None,MessageBoxDefaultButton.Button1) };
			bool isUnitTestBefore=ODBuild.IsUnitTest;
			try {
				StaRunner.Run(() => {
					ODBuild.IsUnitTest=true;
					Thread.CurrentThread.CurrentCulture=Thread.CurrentThread.CurrentUICulture=new CultureInfo("en-US",false);
					DocScreenshotDb.Create(dbName);
					long patNum=DocSampleData.Insert().PatNumSelected;
					List<long> listClaimNums=new List<long> { AccountClaimDeliveryGallery.InsertClaim(patNum,"W"),AccountClaimDeliveryGallery.InsertClaim(patNum,"W") };
					UnconfirmedSends.Record(1,Claims.GetQueueList(listClaimNums,0,0).ToList(),EtransType.ClaimSent,214,"Synthetic","Look with the clearinghouse for batch 214 before sending again.",1);
					string question=UnconfirmedSends.GetQuestion(Claims.GetQueueList(listClaimNums,0,0).ToList());
					Assert.AreNotEqual("",question);
					listBoxes.Add(("3-before-the-next-send",question,MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2));
				},TimeSpan.FromMinutes(5));
			}
			finally {
				ODBuild.IsUnitTest=isUnitTestBefore;
				DocScreenshotDb.Drop(dbName);
				DocScreenshotDb.RestoreNoDatabaseGuard();
			}
			StaRunner.Run(() => {
				foreach(float scale in new[] { 1f,1.5f }) {
					FitGallery.SetGalleryFont("program");
					PlainLookCopy.SetFrameScaleForTest(typeof(UiMessageBox).Assembly,scale);
					try {
						foreach((string name,string text,MessageBoxButtons buttons,MessageBoxIcon icon,MessageBoxDefaultButton defaultButton) in listBoxes) {
							using FormUiMessageBox formUiMessageBox=new FormUiMessageBox(new UiMessageBoxRequest(text,"",buttons,icon,defaultButton));
							using System.Drawing.Bitmap bitmap=ThemedMessageBoxGallery.Draw(formUiMessageBox);
							bitmap.Save(Path.Combine(folder,name+"-"+(int)Math.Round(scale*100)+".png"),System.Drawing.Imaging.ImageFormat.Png);
						}
					}
					finally {
						PlainLookCopy.SetFrameScaleForTest(typeof(UiMessageBox).Assembly,0);
						UiTheme.SetFontForTest(null);
						DefaultFontOverride.Set(TextFitFontOption.Today,1f);
					}
				}
			},TimeSpan.FromMinutes(5));
		}

		private static string Begin(string variable=VARIABLE_FOLDER) {
			string folder=Environment.GetEnvironmentVariable(variable)??"";
			if(folder=="") {
				Assert.Inconclusive("Opt-in: "+variable+" names the folder.");
			}
			Directory.CreateDirectory(folder);
			return folder;
		}
	}
}
