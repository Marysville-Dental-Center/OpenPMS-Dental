// The gallery of CH-DELIVERY (docs/specs/consistency-fixes.md, section 1; docs/port-notes/CH-DELIVERY.md): Edit Claim's Delivery row in each state
// and the Outstanding Insurance Claims' Delivery field, as FitGallery draws them in its states "delivery-<state>"
// (OpenPmsDental.FormClaimEdit#delivery-failed, ...) and "delivery" (OpenPmsDental.FormRpOutstandingIns#delivery), and Claims to Send's Failed with
// its corrected line and a claim sent again since ("delivery-failed" of OpenPmsDental.FormClaimsHeld; OPMS_CHDELIVERY_BEFORE=1 puts main's line back
// for the before picture, the only change there being that text and the Sent again state). FitGallery runs no Load and has no
// database, so the state is made here: a sent claim (Claim Status Sent, a date sent) and its delivery as the OpenPMS API would give it, shown
// through Edit Claim's own Delivery_Show, by name, when the build has it (the before pictures, drawn from main, have no such method and show the
// window unchanged); the outstanding claims' grid with fictional rows, and the Delivery column when the build has the field (_dictDeliveryCells).
// Gallery_ClaimDeliveryQuestions draws the questions Edit Claim asks (Send Later and Send Now, Send Again before CH-SENDNOW, and before a held, mailed or sending claim is sent again) as the
// program's message box shows them on this desktop (opt-in: OPMS_CHDELIVERY_QUESTIONS names the folder). Fictional names and numbers only;
// no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Eclaims;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	///<summary>The gallery's preparation of Edit Claim's Delivery row and the outstanding claims' Delivery field (FitGallery, after its sample
	///content), and the questions' pictures.</summary>
	[TestClass]
	public class ClaimDeliveryGallery {
		public const string WINDOW_CLAIM="OpenPmsDental.FormClaimEdit";
		public const string WINDOW_OUTSTANDING="OpenPmsDental.FormRpOutstandingIns";
		public const string WINDOW_HELD="OpenPmsDental.FormClaimsHeld";
		///<summary>"1": the before picture of Claims to Send's Failed, with main's line over the grid.</summary>
		public const string VARIABLE_BEFORE="OPMS_CHDELIVERY_BEFORE";
		///<summary>Claims to Send's Failed line on main (before CH-DELIVERY), for the before picture.</summary>
		private const string TextFailedInfoMain="A failed claim is not sent again from here: it may have reached the payer's site part way. Read its "
			+"reason, look for the claim on the payer's site first, then send it another way if it is not there (a printed claim from Insurance Claims).";
		public const string VARIABLE_QUESTIONS="OPMS_CHDELIVERY_QUESTIONS";
		private const string STATE_PREFIX="delivery";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Static;

		public static void Prepare(Control root,string window,string state) {
			if(!state.StartsWith(STATE_PREFIX,StringComparison.Ordinal)) {
				return;
			}
			Form? form=root as Form ?? root.FindForm();
			if(form==null) {
				return;
			}
			if(window==WINDOW_CLAIM) {
				PrepareClaim(form,state.Substring(STATE_PREFIX.Length).TrimStart('-'));
			}
			else if(window==WINDOW_OUTSTANDING) {
				PrepareOutstanding(form);
			}
			else if(window==WINDOW_HELD) {
				PrepareHeldFailed(form);
			}
		}

		///<summary>A claim sent on 12/07/2026 and its newest delivery in state.</summary>
		private static void PrepareClaim(Form form,string state) {
			OpenPmsDental.UI.ComboBox comboClaimStatus=(OpenPmsDental.UI.ComboBox)Get(form,"comboClaimStatus");
			comboClaimStatus.Items.Clear();
			comboClaimStatus.Items.Add("Waiting to Send");
			comboClaimStatus.Items.Add("Sent");
			comboClaimStatus.Items.Add("Received");
			comboClaimStatus.SelectedIndex=1;
			((Control)Get(form,"textDateSent")).Text="12/07/2026";
			((Control)Get(form,"textDateSentOrig")).Text="12/07/2026";
			((Control)Get(form,"textDateService")).Text="12/01/2026";
			((Control)Get(form,"textDateRec")).Text="";
			MethodInfo? methodInfo=form.GetType().GetMethod("Delivery_Show",FLAGS);
			if(methodInfo==null) {
				return;//main: no Delivery row
			}
			methodInfo.Invoke(form,new object[] { MakeState(state) });
		}

		///<summary>The state's delivery, as the API would give it, through the program's own GetState.</summary>
		public static ClaimDeliveryState MakeState(string state) {
			ClearinghouseDelivery clearinghouseDelivery=new ClearinghouseDelivery { DeliveryNum=41,BatchNum=7,ClaimIdentifier="EX1041",ClaimNum=1041,
				PatNum=2041,PayerNum=3 };
			ClearinghouseDeliveryPart clearinghouseDeliveryPart=new ClearinghouseDeliveryPart { PartNum=1,Channel="Electronic",Contents=new List<string> { "Claim" } };
			clearinghouseDelivery.Parts.Add(clearinghouseDeliveryPart);
			switch(state) {
				case "held":
					clearinghouseDelivery.State=clearinghouseDeliveryPart.State="Held";
					break;
				case "failed":
					clearinghouseDelivery.State=clearinghouseDeliveryPart.State="Failed";
					clearinghouseDeliveryPart.FailReason="The payer's site refused the subscriber ID.";
					break;
				case "tomail":
					clearinghouseDelivery.State=clearinghouseDeliveryPart.State="AwaitingMail";
					clearinghouseDeliveryPart.Channel="Mail";
					clearinghouseDeliveryPart.MailingNum=12;
					break;
				case "sending":
					clearinghouseDelivery.State=clearinghouseDeliveryPart.State="Sent";
					break;
				case "delivered":
					clearinghouseDelivery.State=clearinghouseDeliveryPart.State="Confirmed";
					clearinghouseDeliveryPart.ConfirmationNumber="EX-55501";
					break;
				case "cancelled":
					clearinghouseDelivery.State=clearinghouseDeliveryPart.State="Cancelled";
					break;
				case "unknown":
					return OpenPmsApiClaimDelivery.GetStateUnknown("The OpenPMS API could not be reached: the connection was refused.");
				case "nopermission":
					return OpenPmsApiClaimDelivery.GetStateNoPermission();
				default:
					return OpenPmsApiClaimDelivery.GetState(null);
			}
			return OpenPmsApiClaimDelivery.GetState(clearinghouseDelivery);
		}

		///<summary>Fictional outstanding claims, the default fields (no clinics), and the Delivery field after DateSent when the build has it.</summary>
		private static void PrepareOutstanding(Form form) {
			bool hasDelivery=form.GetType().GetField("_dictDeliveryCells",FLAGS)!=null;
			GridOD gridMain=(GridOD)Get(form,"gridMain");
			List<(string name,int width)> listFields=new List<(string,int)> { ("Carrier",200),("Phone",100),("Type",55),("User",60),("PatName",117),
				("DateService",75),("DateSent",70) };
			if(hasDelivery) {
				listFields.Add(("Delivery",70));
			}
			listFields.AddRange(new[] { ("DateSentOrig",83),("TrackStat",100),("DateStat",70),("Error",50),("Amount",60) });
			string[][] arrayRows={
				new[] { "Example Dental Plan","555-0100","Pri","admin","Example, Avery","12/01/2026","12/07/2026",OpenPmsApiClaimDelivery.CellHeld,"12/07/2026","-","12/07/2026","-","245.00" },
				new[] { "Example Mutual","555-0101","Pri","admin","Sample, Jordan","11/24/2026","12/02/2026",OpenPmsApiClaimDelivery.CellFailed,"12/02/2026","-","12/02/2026","-","1,180.00" },
				new[] { "Sample Benefits","555-0102","Sec","admin","Test, Riley","11/20/2026","11/30/2026",OpenPmsApiClaimDelivery.CellToMail,"11/30/2026","-","11/30/2026","-","96.00" },
				new[] { "Example Dental Plan","555-0100","Pri","admin","Example, Casey","11/12/2026","11/18/2026","","11/18/2026","-","11/18/2026","-","412.50" },
				new[] { "Example Mutual","555-0101","Pri","admin","Sample, Morgan","11/05/2026","11/10/2026",OpenPmsApiClaimDelivery.CellUnknown,"11/10/2026","-","11/10/2026","-","78.00" },
			};
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			foreach((string name,int width) in listFields) {
				gridMain.Columns.Add(new GridColumn(name,width));
			}
			gridMain.ListGridRows.Clear();
			foreach(string[] arrayRow in arrayRows) {
				GridRow gridRow=new GridRow();
				for(int i=0;i<arrayRow.Length;i++) {
					if(i==7 && !hasDelivery) {
						continue;
					}
					gridRow.Cells.Add(arrayRow[i]);
				}
				gridMain.ListGridRows.Add(gridRow);
			}
			gridMain.EndUpdate();
		}

		///<summary>Claims to Send's Failed: its line over the grid and fictional failed claims, the second one sent again since.</summary>
		private static void PrepareHeldFailed(Form form) {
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
			MethodInfo methodFillInfo=form.GetType().GetMethod("FillInfo",FLAGS) ?? throw new MissingMethodException(form.GetType().Name,"FillInfo");
			methodFillInfo.Invoke(form,null);
			if(isBefore) {
				((Control)Get(form,"labelInfo")).Text=TextFailedInfoMain;
			}
			DateTime dateTime=new DateTime(2026,12,7,9,15,0);
			List<HeldClaimRow> listRows=new List<HeldClaimRow> {
				new HeldClaimRow { DeliveryNum=41,ClaimNum=1041,DateCreated=dateTime,PatientName="Sample, Jordan",CarrierName="Example Mutual",
					ClaimIdentifier="EX1041",How="Electronic",State="Failed",Reason="The payer's site refused the subscriber ID." },
				new HeldClaimRow { DeliveryNum=38,ClaimNum=1038,DateCreated=dateTime.AddDays(-2),PatientName="Example, Casey",CarrierName="Example Dental Plan",
					ClaimIdentifier="EX1038",How="Electronic",State=isBefore ? "Failed" : OpenPmsApiClaimDelivery.StateSentAgain,
					Reason="The payer's site did not answer." },
			};
			MethodInfo methodFillGrid=form.GetType().GetMethod("FillGrid",FLAGS) ?? throw new MissingMethodException(form.GetType().Name,"FillGrid");
			methodFillGrid.Invoke(form,new object[] { listRows });
		}

		#region The questions
		private const int WM_COMMAND=0x0111;
		private const int IDCANCEL=2;
		private const int IDNO=7;

		[DllImport("user32.dll",CharSet=CharSet.Unicode)]
		private static extern IntPtr FindWindow(string? className,string windowName);
		[DllImport("user32.dll")]
		private static extern bool PrintWindow(IntPtr hwnd,IntPtr hdc,uint flags);
		[DllImport("user32.dll")]
		private static extern bool GetWindowRect(IntPtr hwnd,out RECT rect);
		[DllImport("user32.dll")]
		private static extern bool PostMessage(IntPtr hwnd,int msg,IntPtr wParam,IntPtr lParam);

		[StructLayout(LayoutKind.Sequential)]
		private struct RECT {
			public int Left;
			public int Top;
			public int Right;
			public int Bottom;
		}

		[TestMethod]
		public void Gallery_ClaimDeliveryQuestions() {
			string? folder=Environment.GetEnvironmentVariable(VARIABLE_QUESTIONS);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_QUESTIONS+" names the folder for the claim delivery questions (a desktop session is needed).");
			}
			Directory.CreateDirectory(folder!);
			Func<string,string> funcSame=x => x;
			ClaimDeliveryState claimDeliveryStateFailed=MakeState("failed");
			Show(folder!,"question-sendagain","Send Later",OpenPmsApiClaimDelivery.GetSendAgainQuestion(claimDeliveryStateFailed,funcSame),
				MessageBoxButtons.YesNo,IDNO);
			Show(folder!,"question-sendnow","Send Now",OpenPmsApiClaimDelivery.GetSendNowQuestion(claimDeliveryStateFailed,funcSame),
				MessageBoxButtons.YesNo,IDNO);//CH-SENDNOW
			foreach(string state in new[] { "held","tomail","sending","unknown" }) {
				ClaimResendQuestion? claimResendQuestion=OpenPmsApiClaimDelivery.GetResendQuestion(MakeState(state));
				Assert.IsNotNull(claimResendQuestion,state);
				MessageBoxButtons messageBoxButtons=claimResendQuestion!.ListChoices.Count==3 ? MessageBoxButtons.YesNoCancel : MessageBoxButtons.YesNo;
				Show(folder!,"question-"+state,"Delivery",OpenPmsApiClaimDelivery.GetQuestionText(claimResendQuestion,funcSame),messageBoxButtons,
					messageBoxButtons==MessageBoxButtons.YesNoCancel ? IDCANCEL : IDNO);
			}
		}

		///<summary>Shows the message box as Edit Claim does, captures it once it is up and answers it (idClose). CH-RETRY's questions
		///(ClaimRetryGallery) pass their icon and default button. THEMED-MSGBOX: the program's themed box (UiMessageBox), found by its caption and
		///marker; isWindows shows Windows' own box for a before picture, found by Windows' dialog class.</summary>
		internal static void Show(string folder,string name,string caption,string text,MessageBoxButtons messageBoxButtons,int idClose,
			MessageBoxIcon messageBoxIcon=MessageBoxIcon.None,MessageBoxDefaultButton messageBoxDefaultButton=MessageBoxDefaultButton.Button1,
			bool isWindows=false,string[]? arrayLabels=null)
		{
			string captionUnique=caption+" ";//a caption no other window has
			Exception? exceptionCapture=null;
			Thread thread=new Thread(() => {
				try {
					IntPtr hwnd=IntPtr.Zero;
					for(int i=0;i<100 && hwnd==IntPtr.Zero;i++) {
						Thread.Sleep(100);
						hwnd=isWindows ? FindWindow("#32770",captionUnique) : FindThemedBox(captionUnique);
					}
					if(hwnd==IntPtr.Zero) {
						throw new InvalidOperationException("The message box "+name+" did not show.");
					}
					Thread.Sleep(300);
					GetWindowRect(hwnd,out RECT rect);
					using(Bitmap bitmap=new Bitmap(rect.Right-rect.Left,rect.Bottom-rect.Top)) {
						using(Graphics g=Graphics.FromImage(bitmap)) {
							IntPtr hdc=g.GetHdc();
							try {
								PrintWindow(hwnd,hdc,2);//PW_RENDERFULLCONTENT
							}
							finally {
								g.ReleaseHdc(hdc);
							}
						}
						bitmap.Save(Path.Combine(folder,name+".png"),ImageFormat.Png);
					}
					PostMessage(hwnd,WM_COMMAND,new IntPtr(idClose),IntPtr.Zero);
				}
				catch(Exception ex) when(ex is InvalidOperationException || ex is ExternalException || ex is ArgumentException) {
					exceptionCapture=ex;
				}
			});
			thread.IsBackground=true;
			thread.Start();
			if(isWindows) {
				StaRunner.Run(() => MessageBox.Show(text,captionUnique,messageBoxButtons,messageBoxIcon,messageBoxDefaultButton),TimeSpan.FromSeconds(30));
			}
			else if(arrayLabels!=null) {//by its name: this file is also built with the code before it
				StaRunner.Run(() => typeof(UiMessageBox).GetMethod("ShowLabels")!.Invoke(null,new object?[] { null,text,captionUnique,messageBoxButtons,arrayLabels,messageBoxIcon,messageBoxDefaultButton }),
					TimeSpan.FromSeconds(30));
			}
			else {
				StaRunner.Run(() => UiMessageBox.Show(text,captionUnique,messageBoxButtons,messageBoxIcon,messageBoxDefaultButton),TimeSpan.FromSeconds(30));
			}
			thread.Join(TimeSpan.FromSeconds(15));
			if(exceptionCapture!=null) {
				throw new AssertFailedException(exceptionCapture.Message,exceptionCapture);
			}
		}

		[DllImport("user32.dll",CharSet=CharSet.Unicode)]
		private static extern IntPtr GetProp(IntPtr hwnd,string name);

		///<summary>The program's themed message box with the caption (its marker property), or zero.</summary>
		private static IntPtr FindThemedBox(string caption) {
			IntPtr hwnd=FindWindow(null,caption);
			return hwnd!=IntPtr.Zero && GetProp(hwnd,FormUiMessageBox.PROPERTY_MARKER)!=IntPtr.Zero ? hwnd : IntPtr.Zero;
		}
		#endregion The questions

		private static object Get(Form form,string name) {
			FieldInfo fieldInfo=form.GetType().GetField(name,FLAGS) ?? throw new MissingFieldException(form.GetType().Name,name);
			return fieldInfo.GetValue(form) ?? throw new InvalidOperationException(name+" is null.");
		}
	}
}
