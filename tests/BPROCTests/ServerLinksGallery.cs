// The pictures of the program links that the OpenPMS API calls (docs/port-notes/READS-L1.md): QuickBooks Online, prescription monitoring and postcards, at 100% and at 150% by the program's own zoom.
// Opt-in: OPMS_SERVER_LINKS_GALLERY names the folder of the pictures. Synthetic data only; nothing is asked of any service.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.ProgramLinks;
using OpenPmsDentalBusiness.PostcardMania;
using OpenPmsDentalTests;
using UnitTestsCore;
using Deposit=OpenPmsDentalBusiness.Deposit;
using PostcardOrder=OpenPmsDentalBusiness.Api.PostcardOrder;

namespace BPROCTests {
	[TestClass]
	public class ServerLinksGallery {
		[TestMethod]
		[Timeout(300000)]
		public void Windows_At100And150() {
			string folder=Environment.GetEnvironmentVariable("OPMS_SERVER_LINKS_GALLERY")??"";
			if(folder=="") {
				Assert.Inconclusive("Opt-in: OPMS_SERVER_LINKS_GALLERY names the folder for the pictures.");
			}
			ProcDb.Begin();
			folder=Path.Combine(folder,"links");
			PrefT.UpdateString(PrefName.PracticeTitle,"Example Dental");
			PrefT.UpdateString(PrefName.PracticeAddress,"100 Example Street");
			PrefT.UpdateString(PrefName.PracticeAddress2,"");
			PrefT.UpdateString(PrefName.PracticeCity,"Exampleville");
			PrefT.UpdateString(PrefName.PracticeST,"CA");
			PrefT.UpdateString(PrefName.PracticeZip,"90000");
			Directory.CreateDirectory(folder);
			PostcardManiaProgram.EnsureProgram();
			Programs.InsertIfMissing(ProgramName.Bamboo,"Bamboo");
			Programs.RefreshCache();
			ProgramProperties.RefreshCache();
			Deposit deposit=new Deposit { DateDeposit=new DateTime(2026,12,21),Amount=1250.5,Memo="Monday",Batch="",BankAccountInfo="" };
			deposit.DepositNum=Deposits.Insert(deposit);
			PostcardOrder postcardOrder=new PostcardOrder { PostcardOrderNum=5,State="InDoubt",Reference="ops-0-20261221101500-k4m9xz",StartedAt=new DateTimeOffset(2026,12,21,10,15,0,TimeSpan.FromHours(-5)),DesignID=4711,
				MailClass="FirstClass",MailDate=new DateOnly(2026,12,28),Recipients=212,EstimatedTotal=137.8m,Environment="Production" };
			using TestUser testUser=new TestUser(EnumPermType.Advertising,EnumPermType.Setup,EnumPermType.DepositSlips,EnumPermType.ManageHighSecurityProgProperties);
			foreach(int percent in new[] { 100,150 }) {
				string Name(string name) => Path.Combine(folder,name+"-"+percent+".png");
				WindowRig.Run(() => {
					using FormCardTransactionSettle formSettleDeposit=new FormCardTransactionSettle(new QuickBooksOnlineQuestion(deposit,new DepositQuickBooksOnlineSend { State="InDoubt",
						StartedAt=new DateTimeOffset(2026,12,21,16,2,0,TimeSpan.FromHours(-5)),Found=new List<DepositQuickBooksOnlineSendFoundItem> {
							new DepositQuickBooksOnlineSendFoundItem { ID="184",IsSinceSend=true,CreatedAt=new DateTimeOffset(2026,12,21,16,3,0,TimeSpan.FromHours(-5)),AccountName="Checking",Memo="Monday" } } }));
					Draw(formSettleDeposit,Name("1-quickbooks-deposit-question"),percent);
					using FormQuickBooksOnlineAuthorization formAuthorizationBefore=new FormQuickBooksOnlineAuthorization(null);
					Draw(formAuthorizationBefore,Name("2-quickbooks-connect-before"),percent);
					using FormQuickBooksOnlineAuthorization formAuthorization=new FormQuickBooksOnlineAuthorization(null,isAddressOnly:true);
					Draw(formAuthorization,Name("2-quickbooks-connect"),percent);
					using FormDepositEdit formDepositEditBefore=new FormDepositEdit(deposit.Copy());
					Draw(formDepositEditBefore,Name("3-deposit-slip-in-doubt-before"),percent,() => {
						OpenPmsDental.UI.Button butSendQB=WindowRig.Get<OpenPmsDental.UI.Button>(formDepositEditBefore,"butSendQB");
						butSendQB.Visible=true;
						butSendQB.Text="&Send QBO";
					});
					using FormDepositEdit formDepositEdit=new FormDepositEdit(deposit.Copy());
					Draw(formDepositEdit,Name("3-deposit-slip-in-doubt"),percent,() => {
						OpenPmsDental.UI.Button butSendQB=WindowRig.Get<OpenPmsDental.UI.Button>(formDepositEdit,"butSendQB");
						butSendQB.Visible=true;
						butSendQB.Text="&Check QBO";
					});
					const string certificate="Example Dental; issued by Example Issuer; expires 5/15/2027; 0F1E2D3C4B5A69788796A5B4C3D2E1F001122334";
					using FormPdmpClientCertificate formCertificateBefore=new FormPdmpClientCertificate(Programs.GetCur(ProgramName.Bamboo),0);
					Draw(formCertificateBefore,Name("4-monitoring-certificate-before"),percent,() => WindowRig.Get<Control>(formCertificateBefore,"textCurrent").Text=certificate);
					ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.ReferenceData;
					using FormPdmpClientCertificate formPdmpClientCertificate=new FormPdmpClientCertificate(Programs.GetCur(ProgramName.Bamboo),0);
					Draw(formPdmpClientCertificate,Name("4-monitoring-certificate"),percent,() => {
						WindowRig.Set(formPdmpClientCertificate,"_numFill",1000);//an answer that comes later is not shown
						WindowRig.Get<Control>(formPdmpClientCertificate,"textCurrent").Text=certificate;
					});
					ApiRouting.FuncIsReadRoutedOverride=null;
					using FormAdvertisingPostcardsSend formSendBefore=new FormAdvertisingPostcardsSend();
					Draw(formSendBefore,Name("5-postcards-order-in-doubt-before"),percent,() => {
						//The account is entered, as in the other picture; nothing of the server's shows.
						WindowRig.Set(formSendBefore,"_isByServer",true);
						WindowRig.Set(formSendBefore,"_postcardsState",new PostcardsState { IsConfigured=true,IsAgreementOnFile=true,Environment="Production",OpenOrders=new List<PostcardOrder>() });
						WindowRig.Set(formSendBefore,"_listOrders",new List<PcmOrder> { new PcmOrder { OrderID=88213,BatchID=5120,DesignID=4711,Status="Pending",OrderDate=new DateTime(2026,12,21).ToShortDateString(),ExtRefNbr="ops-0-20261221093000-p7q2wd" } });
						WindowRig.Call(formSendBefore,"FillGridOrders");
						WindowRig.Get<GridOD>(formSendBefore,"gridOrders").SetSelected(0);
						WindowRig.Call(formSendBefore,"UpdateUi");
					});
					using FormAdvertisingPostcardsSend formSend=new FormAdvertisingPostcardsSend();
					Draw(formSend,Name("5-postcards-order-in-doubt"),percent,() => {
						WindowRig.Set(formSend,"_isByServer",true);
						WindowRig.Set(formSend,"_postcardsState",new PostcardsState { IsConfigured=true,IsAgreementOnFile=true,Environment="Production",OpenOrders=new List<PostcardOrder> { postcardOrder } });
						WindowRig.Set(formSend,"_listOrders",new List<PcmOrder> { new PcmOrder { OrderID=88213,BatchID=5120,DesignID=4711,Status="Pending",OrderDate=new DateTime(2026,12,21).ToShortDateString(),ExtRefNbr="ops-0-20261221093000-p7q2wd" } });
						WindowRig.Call(formSend,"FillGridOrders");
						WindowRig.Get<GridOD>(formSend,"gridOrders").SetSelected(0);
						WindowRig.Call(formSend,"UpdateUi");
					});
					using FormCardTransactionSettle formSettleOrder=new FormCardTransactionSettle(new PostcardOrderQuestion(postcardOrder,x => x()));
					Draw(formSettleOrder,Name("6-postcard-order-question"),percent);
					foreach(bool isAfter in new[] { false,true }) {
						using FormDeposits formDeposits=new FormDeposits();
						Draw(formDeposits,Name("7-deposit-list"+(isAfter ? "" : "-before")),percent,() => {
							List<Deposit> listDeposits=new List<Deposit> { new Deposit { DepositNum=3000001,DateDeposit=new DateTime(2026,12,18),Amount=842 },deposit.Copy(),new Deposit { DepositNum=3000000,DateDeposit=new DateTime(2026,12,22),Amount=310.25 } };
							WindowRig.Set(formDeposits,"_listDeposits",listDeposits);
							if(isAfter) {
								WindowRig.Set(formDeposits,"_dictUnsettled",new Dictionary<long,QuickBooksOnlineOutcome> { [deposit.DepositNum]=QuickBooksOnlineOutcome.InDoubt });
							}
							WindowRig.Call(formDeposits,"DrawGrid");
						});
					}
				});
			}
			Assert.AreEqual(24,Directory.GetFiles(folder,"*.png").Length);
		}

		private static void Draw(FormODBase form,string path,int percent,Action? actionShown=null) {
			form.StartPosition=FormStartPosition.Manual;
			form.Location=new Point(-8000,0);
			form.ShowInTaskbar=false;
			int zoomOld=ComputerPrefs.LocalComputer.Zoom;
			ComputerPrefs.LocalComputer.Zoom=percent;
			try {
				form.Show();
				Application.DoEvents();
				actionShown?.Invoke();
				Application.DoEvents();
				using Bitmap bitmap=new Bitmap(form.PanelClient.Width,form.PanelClient.Height);
				form.PanelClient.DrawToBitmap(bitmap,new Rectangle(Point.Empty,form.PanelClient.Size));
				bitmap.Save(path,System.Drawing.Imaging.ImageFormat.Png);
				form.Close();
			}
			finally {
				ComputerPrefs.LocalComputer.Zoom=zoomOld;
			}
		}
	}
}
