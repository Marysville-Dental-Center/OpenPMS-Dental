// The gallery of LEGACY-SEND's slice LS-6 (docs/port-notes/LEGACY-LS6.md): Insurance Claims and Edit Claim opened on this run's scratch database, Clearinghouses, and the questions, each at 100% and 150%.
// OPMS_LEGACYLS6_GALLERY names the folder: before/ has the windows as they are while the setting's second row is not there, after/ as they are once it is. Fictional data only.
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

namespace UiRefreshTests {
	[TestClass]
	public class LegacySendGallery {
		public const string VARIABLE_FOLDER="OPMS_LEGACYLS6_GALLERY";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;
		private const string COMPUTER="FRONT-DESK";

		private static LegacyOpenClaim MakeOpen(long claimNum,bool isUnknown) {
			DateTime dateTimeBegun=DateTime.Today.AddHours(15).AddMinutes(isUnknown ? 5 : 40);
			return new LegacyOpenClaim { ClaimNum=claimNum,LegacySendNum=isUnknown ? 31 : 32,IsUnknown=isUnknown,DateTimeBegun=dateTimeBegun,DateTimeExpected=dateTimeBegun.AddMinutes(15),UserNum=1,
				UserName="Sample",ComputerName=COMPUTER };
		}

		private static void Call(object window,string method,params object?[] arrayArgs) {
			(window.GetType().GetMethod(method,FLAGS)??throw new MissingMethodException(window.GetType().Name,method)).Invoke(window,arrayArgs);
		}

		private static void SetSendingOnlyRow(bool isThere) {
			DataCore.NonQ("DELETE FROM forksetting WHERE SettingKey IN('"+ClaimsLegacySetting.KEY_SENDING_ONLY+"','"+ClaimsLegacySetting.KEY_LEGACY+"')");
			DataCore.NonQ("INSERT INTO forksetting (SettingKey,SettingValue) VALUES('"+ClaimsLegacySetting.KEY_LEGACY+"','1')");
			if(isThere) {
				DataCore.NonQ("INSERT INTO forksetting (SettingKey,SettingValue) VALUES('"+ClaimsLegacySetting.KEY_SENDING_ONLY+"','1')");
			}
			ForkSettings.GetTableFromCache(true);
		}

		[TestMethod]
		public void Gallery_Windows() {
			string folder=Begin();
			List<string> listFailed=new List<string>();
			List<string> listSaved=new List<string>();
			string dbName=DocScreenshotDb.NewName();
			bool isUnitTestBefore=ODBuild.IsUnitTest;
			CultureInfo cultureInfo=new CultureInfo("en-US",false);
			CultureInfo? cultureInfoDefaultBefore=CultureInfo.DefaultThreadCurrentCulture;
			CultureInfo.DefaultThreadCurrentCulture=cultureInfo;
			ApiRouting.FuncIsRoutedOverride=x => false;//the program's own data; no API is asked
			try {
				StaRunner.Run(() => {
					ODBuild.IsUnitTest=true;
					Thread.CurrentThread.CurrentCulture=Thread.CurrentThread.CurrentUICulture=cultureInfo;
					DocScreenshotDb.Create(dbName);
					long patNum=DocSampleData.Insert().PatNumSelected;
					FormOpenDental.PatNumCur=patNum;
					string clearinghouseNum=POut.Long(PrefC.GetLong(PrefName.ClearinghouseDefaultDent));
					DataCore.NonQ("DELETE FROM clearinghouse WHERE ClearinghouseNum!="+clearinghouseNum);//the practice's own only
					DataCore.NonQ("UPDATE clearinghouse SET ResponsePath='',ExportPath='C:\\\\Claims\\\\',Description='Example Clearinghouse',Eformat="+POut.Int((int)ElectronicClaimFormat.x837D_5010_dental)
						+",CommBridge=0 WHERE ClearinghouseNum="+clearinghouseNum);
					Cache.Refresh(InvalidType.ClearHouses);
					long claimNumSending=AccountClaimDeliveryGallery.InsertClaim(patNum,"W");
					long claimNumUnknown=AccountClaimDeliveryGallery.InsertClaim(patNum,"W");
					AccountClaimDeliveryGallery.InsertClaim(patNum,"W");
					Dictionary<long,LegacyOpenClaim> dictOpen=new Dictionary<long,LegacyOpenClaim> { [claimNumSending]=MakeOpen(claimNumSending,false),[claimNumUnknown]=MakeOpen(claimNumUnknown,true) };
					DesignSheetWindows.IsPrintingWithoutChildren=true;
					try {
						DesignSheetWindows.IsGridPaintedAtDpi=true;//at 150% the grids' and the tabs' text as large as Windows draws it
						DesignSheetWindows.IsTabControlPaintedAtDpi=true;
						foreach(string side in new[] { "before","after" }) {
							bool isAfter=side=="after";
							string folderSide=Path.Combine(folder,side);
							Directory.CreateDirectory(folderSide);
							SetSendingOnlyRow(isAfter);
							foreach(int percent in new[] { 100,150 }) {
								DesignSheetWindows.PaintDpiScale=percent/100f;
								DocScreenshots.Save(folderSide,"1-insurance-claims-"+percent,listSaved,listFailed,() => DocScreenshots.DrawDialog(new FormClaimsSend(),form => {
									if(isAfter) {
										typeof(FormClaimsSend).GetField("_dictLegacyOpen",FLAGS)!.SetValue(form,dictOpen);
									}
									if(percent!=100) {
										MayBeWithPayerGallery.LayOutAt(form,percent/100f);
										Call(form,"FillHistory");
									}
									Call(form,"FillGrid",false,false);
								}));
								foreach((string name,long claimNum) in new[] { ("being-sent",claimNumSending),("may-have-been-sent",claimNumUnknown) }) {
									DocScreenshots.Save(folderSide,"2-edit-claim-"+name+"-"+percent,listSaved,listFailed,() => {
										FormClaimEdit formClaimEdit=new FormClaimEdit(Claims.GetClaim(claimNum),Patients.GetPat(patNum),Patients.GetFamily(patNum));
										return DocScreenshots.DrawDialog(formClaimEdit,form => {
											if(isAfter) {
												Call(form,"LegacySend_Show",dictOpen[claimNum]);
											}
											if(percent!=100) {
												MayBeWithPayerGallery.LayOutAt(form,percent/100f);
												Call(form,"FillGrids",false);//their rows and columns at the scale
											}
										});
									});
								}
								DocScreenshots.Save(folderSide,"3-clearinghouses-"+percent,listSaved,listFailed,() => DocScreenshots.DrawDialog(new FormClearinghouses(),form => {
									if(typeof(FormClearinghouses).GetField("_groupClaims",FLAGS)!.GetValue(form)==null) {
										Call(form,"MakeGroupClaims");
									}
									if(percent!=100) {
										MayBeWithPayerGallery.LayOutAt(form,percent/100f);
										Call(form,"FillGrid");
									}
								}));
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
				ApiRouting.FuncIsRoutedOverride=null;
				typeof(ApiConnection).GetField("_isAddressRead",FLAGS)!.SetValue(null,false);
				FormOpenDental.PatNumCur=0;
				DocScreenshotDb.Drop(dbName);
				DocScreenshotDb.RestoreNoDatabaseGuard();
			}
			Assert.AreEqual(0,listFailed.Count,string.Join("; ",listFailed));
			Assert.AreEqual(16,listSaved.Count);
		}

		///<summary>The boxes: why a claim is not sent or printed now, the question about the other claims of the file, the one before "It did not go out", and Get Reports first.</summary>
		[TestMethod]
		public void Gallery_Questions() {
			string folder=Path.Combine(Begin(),"after");
			Directory.CreateDirectory(folder);
			DateTime dateToday=DateTime.Today;
			List<LegacyOpenClaim> listOpen=new List<LegacyOpenClaim> { MakeOpen(1,true),MakeOpen(2,false),MakeOpen(3,true) };
			List<(string name,string title,string text,MessageBoxButtons buttons,MessageBoxIcon icon,MessageBoxDefaultButton defaultButton)> listBoxes
				=new List<(string,string,string,MessageBoxButtons,MessageBoxIcon,MessageBoxDefaultButton)>();
			LegacySender.FuncReadNamesForTests=x => {
				RecordNameBook recordNameBook=new RecordNameBook();
				foreach(long claimNum in x) {
					recordNameBook.Add(new RecordName(RecordKind.Claim,claimNum,"the claim of "+(claimNum==1 ? "Sample, Jordan, 12/21/2026, Example Mutual" : claimNum==2 ? "Test, Riley, 12/18/2026, Example Dental Plan"
						: "Example, Casey, 12/21/2026, Example Mutual"),"",true));
				}
				return recordNameBook;
			};
			try {
				listBoxes.Add(("4-not-sent-or-printed-now","",LegacyOpenSends.GetStoppedText(listOpen.Take(2).ToList(),dateToday,isOthersStay:true),MessageBoxButtons.OK,MessageBoxIcon.Warning,
					MessageBoxDefaultButton.Button1));
				LegacySettler legacySettler=new LegacySettler(new LegacySendApi(false),1,COMPUTER,x => { },x => {
					listBoxes.Add(("6-it-did-not-go-out","It Did Not Go Out",x,MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2));
					return false;//so the API is not asked
				},x => {
					listBoxes.Add(("5-the-same-file","It Did Not Go Out",x,MessageBoxButtons.YesNoCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button3));
					return true;
				},(text,action) => throw new InvalidOperationException("Nothing is asked of the API here."));
				Assert.IsFalse(legacySettler.Settle(listOpen.ToDictionary(x => x.ClaimNum),new List<long> { 1 },false,dateToday));
			}
			finally {
				LegacySender.FuncReadNamesForTests=null;
			}
			listBoxes.Add(("7-get-reports-first","",ClaimsLegacySetting.TextReportsFirst,MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2));
			Assert.AreEqual(4,listBoxes.Count);
			StaRunner.Run(() => {
				foreach(float scale in new[] { 1f,1.5f }) {
					FitGallery.SetGalleryFont("program");
					PlainLookCopy.SetFrameScaleForTest(typeof(UiMessageBox).Assembly,scale);
					try {
						foreach((string name,string title,string text,MessageBoxButtons buttons,MessageBoxIcon icon,MessageBoxDefaultButton defaultButton) in listBoxes) {
							using FormUiMessageBox formUiMessageBox=new FormUiMessageBox(new UiMessageBoxRequest(text,title,buttons,icon,defaultButton));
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

		private static string Begin() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER)??"";
			if(folder=="") {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder.");
			}
			Directory.CreateDirectory(folder);
			return folder;
		}
	}
}
