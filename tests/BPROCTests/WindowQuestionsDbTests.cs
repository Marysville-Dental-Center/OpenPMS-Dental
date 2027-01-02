// Windows that lost something without a word: Receive Order and a new screening group closed with the X, a screening's sheet that was cancelled, and Manage's messages read again after a break.
// The windows are driven (WindowRig) on this run's scratch database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using Screen=OpenPmsDentalBusiness.Screen;

namespace BPROCTests {
	[TestClass]
	public class WindowQuestionsDbTests {
		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
		}

		///<summary>The window's own answer to being closed. True when it closes.</summary>
		private static bool TryClose(Form form,string method,DialogResult dialogResult) {
			form.DialogResult=dialogResult;
			FormClosingEventArgs formClosingEventArgs=new FormClosingEventArgs(CloseReason.UserClosing,false);
			WindowRig.CallWith(form,method,formClosingEventArgs);
			return !formClosingEventArgs.Cancel;
		}

		///<summary>Close asked, the X did not.</summary>
		[TestMethod]
		public void ReceiveOrder_ClosedWithQuantitiesNotPosted_Asks() {
			foreach((double qty,bool isClosed) in new[] { (0d,true),(3d,false) }) {
				List<string> listMessages=WindowRig.Run(() => {
					using FormSupplyReceive formSupplyReceive=new FormSupplyReceive();
					object receiveRow=Activator.CreateInstance(typeof(FormSupplyReceive).GetNestedType("ReceiveRow",BindingFlags.NonPublic)!)!;
					receiveRow.GetType().GetField("QtyNow")!.SetValue(receiveRow,qty);
					WindowRig.Get<IList>(formSupplyReceive,"_listReceiveRows").Add(receiveRow);
					Assert.AreEqual(isClosed,TryClose(formSupplyReceive,"FormSupplyReceive_FormClosing",DialogResult.Cancel));
				});
				Assert.AreEqual(isClosed ? 0 : 1,listMessages.Count,string.Join(" | ",listMessages));
			}
		}

		///<summary>The X of a new group deleted the screenings of everybody who was screened, without a question.</summary>
		[TestMethod]
		public void NewScreeningGroup_ClosedWithScreenings_Asks_AndNoKeepsThem() {
			ScreenGroup screenGroup=new ScreenGroup { Description="School",SGDate=DateTime.Today,ProvName="" };
			ScreenGroups.Insert(screenGroup);
			Screens.Insert(new Screen { ScreenGroupNum=screenGroup.ScreenGroupNum,ScreenGroupOrder=1,Comments="Synthetic" });
			screenGroup.IsNew=true;
			void Close(bool isYes,bool isClosed) {
				List<string> listMessages=WindowRig.Run(() => {
					using FormScreenGroupEdit formScreenGroupEdit=new FormScreenGroupEdit(screenGroup);
					WindowRig.Set(formScreenGroupEdit,"_listScreens",Screens.GetScreensForGroup(screenGroup.ScreenGroupNum));
					Assert.AreEqual(isClosed,TryClose(formScreenGroupEdit,"FormScreenGroupEdit_FormClosing",DialogResult.Cancel));
				},form => {
					if(!isYes) {
						return false;
					}
					WindowRig.CallThis(form,"Answer",DialogResult.Yes);//as a click on the button
					return true;
				});
				Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
				StringAssert.Contains(listMessages[0],OpenPmsDentalBusiness.Api.AskedRights.FuncIsClosedOverride==null ? "Delete them?" : "the group and its screenings stay");
			}
			//A later server asks for a permission to delete a group with screenings: "Delete them?" would be refused after a Yes, and the group stay without a word of it.
			OpenPmsDentalBusiness.Api.AskedRights.FuncIsClosedOverride=x => x.OperationId=="deleteScreenGroup";
			try {
				Close(isYes:false,isClosed:false);
				Close(isYes:true,isClosed:true);
			}
			finally {
				OpenPmsDentalBusiness.Api.AskedRights.FuncIsClosedOverride=null;
			}
			Assert.AreEqual(1,Screens.GetScreensForGroup(screenGroup.ScreenGroupNum).Count,"Nothing was tried that the server refuses.");
			Assert.IsNotNull(ScreenGroups.GetScreenGroup(screenGroup.ScreenGroupNum));
			Close(isYes:false,isClosed:false);
			Assert.AreEqual(1,Screens.GetScreensForGroup(screenGroup.ScreenGroupNum).Count);
			PatientNoteL.IsLogOffForced=true;
			try {
				Assert.AreEqual(0,WindowRig.Run(() => {
					using FormScreenGroupEdit formScreenGroupEdit=new FormScreenGroupEdit(screenGroup);
					WindowRig.Set(formScreenGroupEdit,"_listScreens",Screens.GetScreensForGroup(screenGroup.ScreenGroupNum));
					Assert.IsTrue(TryClose(formScreenGroupEdit,"FormScreenGroupEdit_FormClosing",DialogResult.Cancel));
				}).Count);
			}
			finally {
				PatientNoteL.IsLogOffForced=false;
			}
			Assert.AreEqual(1,Screens.GetScreensForGroup(screenGroup.ScreenGroupNum).Count,"The program closed the window, nobody gave them up.");
			Close(isYes:true,isClosed:true);
			Assert.AreEqual(0,Screens.GetScreensForGroup(screenGroup.ScreenGroupNum).Count);
		}

		///<summary>The list took what was typed in the sheet, which itself was not saved.</summary>
		[TestMethod]
		public void AScreeningsSheet_Cancelled_ChangesNothingInItsScreening() {
			ScreenGroup screenGroup=new ScreenGroup { Description="School",SGDate=DateTime.Today,ProvName="" };
			ScreenGroups.Insert(screenGroup);
			int count=0;
			WindowRig.Run(() => {
				using FormScreenGroupEdit formScreenGroupEdit=new FormScreenGroupEdit(screenGroup);
				WindowRig.Set(formScreenGroupEdit,"_listScreenPats",new List<ScreenPat>());
				WindowRig.Call(formScreenGroupEdit,"FillGrid");
				WindowRig.Call(formScreenGroupEdit,"AddAnonymousScreensForSheets");
				WindowRig.Call(formScreenGroupEdit,"FillGrid");
				count=10;
				WindowRig.Get<GridOD>(formScreenGroupEdit,"gridMain").SetSelected(0,true);
				WindowRig.CallThis(formScreenGroupEdit,"ViewScreenForPatWithSheets",Screens.GetScreensForGroup(screenGroup.ScreenGroupNum).Single());
			},form => {
				if(!(form is FormSheetFillEdit formSheetFillEdit)) {
					return false;
				}
				count++;
				formSheetFillEdit.SheetCur.SheetFields.Single(x => x.FieldName=="Comments").FieldValue=count==1 ? "Saved" : "Given up";
				if(count!=1) {
					return false;//the second person, and the first one's sheet opened again: closed, nothing saved
				}
				WindowRig.CallWith(formSheetFillEdit,"butOK_Click",EventArgs.Empty);
				return true;
			});
			Assert.AreEqual(11,count,"The sheet was opened again.");
			Assert.AreEqual("Saved",Screens.GetScreensForGroup(screenGroup.ScreenGroupNum).Single().Comments);
		}

		///<summary>After a break in the connection the messages are read again: only today's were, while the list says that it shows those of more days.</summary>
		[TestMethod]
		public void Manage_ReadsItsMessagesAgain_ForAsManyDaysAsItShows() {
			SigMessage sigMessage=new SigMessage { ButtonText="",ToUser="",FromUser="",MessageDateTime=DateTime.Today.AddDays(-2).AddHours(9),AckDateTime=DateTime.Today.AddDays(-2).AddHours(10),
				SigText="Synthetic message "+Guid.NewGuid().ToString("N") };
			SigMessages.Insert(sigMessage);
			DataCore.NonQ("UPDATE sigmessage SET MessageDateTime="+POut.DateT(sigMessage.MessageDateTime)+" WHERE SigMessageNum="+POut.Long(sigMessage.SigMessageNum));//it was inserted as sent now
			WindowRig.Run(() => {
				using ControlManage controlManage=new ControlManage();
				WindowRig.Set(controlManage,"_listSigMessages",new List<SigMessage>());
				bool IsRead(bool isAckShown,string days) {
					WindowRig.Get<OpenPmsDental.UI.CheckBox>(controlManage,"checkIncludeAck").Checked=isAckShown;
					WindowRig.Get<Control>(controlManage,"textDays").Text=days;
					controlManage.RefreshMessages();
					return WindowRig.Get<List<SigMessage>>(controlManage,"_listSigMessages").Any(x => x.SigMessageNum==sigMessage.SigMessageNum);
				}
				Assert.IsTrue(IsRead(isAckShown:true,"3"));
				Assert.IsFalse(IsRead(isAckShown:true,"1"));
				Assert.IsFalse(IsRead(isAckShown:false,"3"),"Those that were acknowledged are not shown.");
				Assert.IsFalse(IsRead(isAckShown:true,"-3"));
			});
		}
	}
}
