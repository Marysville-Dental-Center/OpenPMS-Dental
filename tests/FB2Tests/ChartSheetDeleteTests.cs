// BUGS-SIGNED-NOTES (docs/port-notes/BUGS-SIGNED-NOTES.md): Delete in the Chart's progress notes, with the Chart module on the scratch database: a referral letter kept as a PDF
// needs Sheet Delete and the lock date, as in the sheet's own window, and what the menu does not delete the Delete key does not either. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace FB2Tests {
	[TestClass]
	public class ChartSheetDeleteTests {
		///<summary>A letter of yesterday whose PDF is gone, so that no file is needed.</summary>
		private static Sheet NewSheet(long patNum,SheetTypeEnum sheetType,long sheetDefNum=0) {
			return SheetT.CreateSheet(sheetDefNum,new List<SheetField>(),patNum,docNum:sheetType==SheetTypeEnum.ReferralLetter ? 987654321 : 0,sheetType:sheetType,
				description:"Synthetic "+sheetType);
		}

		///<summary>On an STA thread, connected, with a user of these permissions. Message boxes are answered with their first button, Yes or OK; their texts are returned.</summary>
		private static List<string> Run(EnumPermType[] arrayPermTypes,Action action) {
			List<string> listMessages=new List<string>();
			StaRunner.Run(() => {
				Fb2Db.Begin();
				Fb2Db.LogInWith(arrayPermTypes);
				bool isUnitTestBefore=ODBuild.IsUnitTest;
				ODBuild.IsUnitTest=false;//the real message boxes
				using System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer { Interval=50 };
				timer.Tick+=(sender,e) => {
					FormUiMessageBox? formUiMessageBox=System.Windows.Forms.Application.OpenForms.OfType<FormUiMessageBox>().LastOrDefault();
					if(formUiMessageBox!=null) {
						listMessages.Add(formUiMessageBox.AccessibleDescription??"");
						formUiMessageBox.Controls.OfType<System.Windows.Forms.Button>().First().PerformClick();
					}
				};
				timer.Start();
				try {
					action();
				}
				finally {
					timer.Stop();
					ODBuild.IsUnitTest=isUnitTestBefore;
				}
			});
			return listMessages;
		}

		///<summary>Selects the sheet's row and presses Delete; "Delete the selected item?" is answered Yes.</summary>
		private static void Delete(long patNum,params Sheet[] arraySheets) {
			DictatedExamDbTests.RunChart(patNum,controlChart => {
				GridOld gridProg=DictatedExamDbTests.GetField<GridOld>(controlChart,"gridProg");
				gridProg.SetAll(false);
				for(int i=0;i<gridProg.ListGridRows.Count;i++) {
					if(gridProg.ListGridRows[i].Tag is DataRow dataRow && arraySheets.Any(x => x.SheetNum.ToString()==dataRow["SheetNum"].ToString())) {
						gridProg.SetSelected(i,true);
					}
				}
				Assert.AreEqual(arraySheets.Length,gridProg.SelectedIndices.Length);
				DictatedExamDbTests.Call(controlChart,"DeleteRows");
			});
		}

		private static string IsDeleted(Sheet sheet) {
			return Fb2Db.Scalar("SELECT IsDeleted FROM sheet WHERE SheetNum="+sheet.SheetNum);
		}

		[TestMethod]
		[Timeout(180000)]
		public void ALetterKeptAsPdf_NeedsSheetDelete_AndTheLockDate() {
			long patNum=0;
			List<string> listMessages=Run(new[] { EnumPermType.Setup,EnumPermType.SheetEdit },() => {
				patNum=PatientT.CreatePatient(lName:"Sampleton",fName:"Letter").PatNum;
				Sheet sheet=NewSheet(patNum,SheetTypeEnum.ReferralLetter);
				Delete(patNum,sheet);
				Assert.AreEqual("0",IsDeleted(sheet),"without Sheet Delete");
			});
			Assert.IsTrue(listMessages.Exists(x => x.Contains("Not allowed to delete sheets due to security.") && x.Contains("1 item(s) skipped")),string.Join("|",listMessages));
			Run(new[] { EnumPermType.Setup,EnumPermType.SheetEdit,EnumPermType.SheetDelete },() => {
				string dateLockBefore=PrefC.GetString(PrefName.SecurityLockDate);
				Prefs.UpdateString(PrefName.SecurityLockDate,POut.Date(DateTime.Today,false));
				try {
					Sheet sheetLocked=NewSheet(patNum,SheetTypeEnum.ReferralLetter);
					Delete(patNum,sheetLocked);
					Assert.AreEqual("0",IsDeleted(sheetLocked),"before the lock date");
					SheetDef sheetDef=SheetDefT.CreateSheetDef(SheetTypeEnum.ReferralLetter,"Synthetic letter");
					sheetDef.BypassGlobalLock=BypassLockStatus.BypassAlways;
					SheetDefs.InsertOrUpdate(sheetDef);
					SheetDefs.RefreshCache();
					Sheet sheetBypass=NewSheet(patNum,SheetTypeEnum.ReferralLetter,sheetDef.SheetDefNum);
					Delete(patNum,sheetBypass);
					Assert.AreEqual("1",IsDeleted(sheetBypass),"its layout is excepted from the lock date");
				}
				finally {
					Prefs.UpdateString(PrefName.SecurityLockDate,dateLockBefore);
				}
				Sheet sheet=NewSheet(patNum,SheetTypeEnum.ReferralLetter);
				Delete(patNum,sheet);
				Assert.AreEqual("1",IsDeleted(sheet));
			});
		}

		///<summary>The menu's Delete is off for such a row, the Delete key was not: it deleted any sheet, whatever the user may.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AnotherSheet_IsNotDeletedWithTheDeleteKey() {
			List<string> listMessages=Run(new[] { EnumPermType.Setup,EnumPermType.SheetEdit,EnumPermType.SheetDelete },() => {
				long patNum=PatientT.CreatePatient(lName:"Sampleton",fName:"Exam").PatNum;
				Sheet sheet=NewSheet(patNum,SheetTypeEnum.ExamSheet);
				Delete(patNum,sheet);
				Assert.AreEqual("0",IsDeleted(sheet));
			});
			Assert.IsTrue(listMessages.Exists(x => x.Contains("Not a kind of item that is deleted from here.")),string.Join("|",listMessages));
		}
	}
}
