using System;
using System.Collections.Generic;
using CodeBase;
using CodeBase.VendorDirect;
using Microsoft.Web.WebView2.Core;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.ProgramLinks;
using OpenPmsDentalBusiness.Bridges;

namespace OpenPmsDental {
	///<summary>Opens CareCredit's hosted pages. OS-VENDOR (docs/specs/od-service-jobs-api.md, section 5): every page is asked of the OpenPMS API
	///(openCareCreditPage), which sends the prefill to Synchrony and writes the row; the program opens the PageUrl it returns, and asks the API to
	///pull the row back when the window closes (pullbackCareCreditResponse). The program's own Synchrony client and its pollers are gone; the
	///CareCreditResults job polls every row.</summary>
	public class CareCreditL {
		private const string LOG_FOLDER="CareCredit";

		///<summary>Opens the CareCredit Admin page for a merchant number. Returns the page address, or "" when it could not be opened.</summary>
		public static string LaunchAdminPage(string merchantNum,bool showPage=true) {
			SystemCareCreditPage systemCareCreditPage=TryLaunchCareCreditPage("HM","A",null,0,0,CareCredit.IsMerchantNumberByProv,merchantNum:merchantNum,
				doShowPage:showPage);
			return systemCareCreditPage?.PageUrl??"";
		}

		///<summary>Opens the CareCredit Admin page.</summary>
		public static void LaunchAdminPage(long provNum,long clinicNum,bool isProvOverride) {
			TryLaunchCareCreditPage("HM","A",null,provNum,clinicNum,isProvOverride:isProvOverride);
		}

		///<summary>Opens the CareCredit Credit Application request page. Staff at California locations may not submit applications for patients;
		///there the patient is told to apply directly with CareCredit and nothing is sent (the API refuses it too).</summary>
		public static void LaunchCreditApplicationPage(Patient patient,long provNum,long clinicNum,double purchaseAmt,double estimatedFeeAmt,
			string practiceMemo=null)
		{
			if(IsApplicationRestrictedShowMessage(clinicNum)) {
				return;
			}
			TryLaunchCareCreditPage("AP","C",patient,provNum,clinicNum,CareCredit.IsMerchantNumberByProv,purchaseAmt:purchaseAmt,
				estimatedFeeAmt:estimatedFeeAmt,noteMemo:practiceMemo);
		}

		///<summary>Opens the CareCredit Lookup request page.</summary>
		public static void LaunchLookupPage(Patient patient,long provNum,long clinicNum) {
			TryLaunchCareCreditPage("LU","L",patient,provNum,clinicNum,CareCredit.IsMerchantNumberByProv);
		}

		///<summary>The Purchase request page for a payment, not shown: its row and address, or null when it could not be opened (the user was told).</summary>
		public static SystemCareCreditPage GetPurchasePage(Patient patient,long provNum,long clinicNum,double purchaseAmt,double estimatedFeeAmt,
			string invoiceNum=null,string practiceMemo=null,string promoCode=null,long payNum=0)
		{
			return TryLaunchCareCreditPage("PR","C",patient,provNum,clinicNum,CareCredit.IsMerchantNumberByProv,purchaseAmt:purchaseAmt,
				estimatedFeeAmt:estimatedFeeAmt,invoiceNumber:invoiceNum,noteMemo:practiceMemo,promoCode:promoCode,payNum:payNum,doShowPage:false);
		}

		///<summary>MA-ROUTE-LEDGER: the purchase page of a payment that is not stored: it goes with the request, and the OpenPMS API writes it once CareCredit has the purchase. Not shown; null after
		///telling the user why not.</summary>
		public static SystemCareCreditPage GetPurchasePageForDraft(System.Windows.Forms.IWin32Window owner,Patient patient,long provNum,long clinicNum,double purchaseAmt,
			PaymentToSave paymentToSave)
		{
			if(!IsEnabledShowMessage()) {
				return null;
			}
			SystemCareCreditPageRequest systemCareCreditPageRequest=ProgramLinkRules.GetCareCreditPageRequest("PR","C",patient.PatNum,clinicNum,provNum,CareCredit.IsMerchantNumberByProv,null,
				purchaseAmt,0,purchaseAmt,null,null,null,0);
			SystemCareCreditPage systemCareCreditPage=null;
			if(!LedgerL.TrySave(owner,() => systemCareCreditPage=CardTransactionCalls.OpenCareCreditPage(paymentToSave,systemCareCreditPageRequest,CardRunL.Ask))) {
				return null;
			}
			if(!CareCredit.IsHostedPageUrl(systemCareCreditPage.PageUrl)) {
				MsgBox.Show("CareCreditL","The CareCredit page address is not on the hosted-page host set in CareCredit Setup.");
				return null;
			}
			return systemCareCreditPage;
		}

		///<summary>The QuickScreen request page, not shown: its row and address, or null. The API sends the patient's original batch reference.</summary>
		public static SystemCareCreditPage GetQSPage(Patient patient,long provNum,long clinicNum,double estimatedFeeAmt,string invoiceNum=null,
			string practiceMemo=null)
		{
			if(IsApplicationRestrictedShowMessage(clinicNum)) {
				return null;
			}
			return TryLaunchCareCreditPage("QS","C",patient,provNum,clinicNum,CareCredit.IsMerchantNumberByProv,estimatedFeeAmt:estimatedFeeAmt,
				invoiceNumber:invoiceNum,noteMemo:practiceMemo,doShowPage:false);
		}

		///<summary>Opens the CareCredit quickscreen individual request page (accepting a pre-approval leads to an application, so the California rule
		///applies here too). The API sends the patient's original batch reference.</summary>
		public static void LaunchQuickScreenIndividualPage(Patient patient,long provNum,long clinicNum,double estimatedFeeAmt,string invoiceNum=null,
			string practiceMemo=null)
		{
			if(IsApplicationRestrictedShowMessage(clinicNum)) {
				return;
			}
			TryLaunchCareCreditPage("QS","C",patient,provNum,clinicNum,CareCredit.IsMerchantNumberByProv,estimatedFeeAmt:estimatedFeeAmt,
				invoiceNumber:invoiceNum,noteMemo:practiceMemo);
		}

		///<summary>Opens the CareCredit Refund request page for a recorded transaction: the API takes its patient, amount, payment, reference and
		///merchant number from the row. source: the window that asks, one of CareCreditPageSource.</summary>
		public static void RefundTransaction(CareCreditWebResponse careCreditWebResponse,string source) {
			if(careCreditWebResponse==null) {
				MsgBox.Show("FormPayment","CareCreditWebResponse is null or no longer exists. Request could not be completed.");
				return;
			}
			if(!IsEnabledShowMessage()) {
				return;
			}
			SystemCareCreditPageRequest systemCareCreditPageRequest=ProgramLinkRules.GetCareCreditRefundRequest(
				careCreditWebResponse.CareCreditWebResponseNum,careCreditWebResponse.ClinicNum,source);
			SystemCareCreditPage systemCareCreditPage=OpenPage(systemCareCreditPageRequest);
			if(systemCareCreditPage!=null) {
				ShowPage(systemCareCreditPage,Patients.GetPat(careCreditWebResponse.PatNum));
			}
		}

		///<summary>Opens the CareCredit Refund request page.</summary>
		public static void LaunchRefundPage(Patient patient,long provNum,long clinicNum,double refundAmt,string invoiceNum=null,string practiceMemo=null,
			string promoCode=null)
		{
			TryLaunchCareCreditPage("RF","C",patient,provNum,clinicNum,CareCredit.IsMerchantNumberByProv,refundAmt:refundAmt,
				invoiceNumber:invoiceNum,noteMemo:practiceMemo,promoCode:promoCode);
		}

		///<summary>Opens the CareCredit Reports page.</summary>
		public static void LaunchReportsPage(long provNum,long clinicNum) {
			TryLaunchCareCreditPage("HM","R",null,provNum,clinicNum,CareCredit.IsMerchantNumberByProv);
		}

		///<summary>Opens the purchase page for the self-service link in the Account module.</summary>
		public static void LaunchPurchasePage(Patient patient,double purchaseAmt) {
			TryLaunchCareCreditPage("PR","C",patient,patient.PriProv,patient.ClinicNum,CareCredit.IsMerchantNumberByProv,purchaseAmt:purchaseAmt);
		}

		///<summary>True, after telling the user, when staff may not submit credit applications at this clinic (California).</summary>
		private static bool IsApplicationRestrictedShowMessage(long clinicNum) {
			if(!CareCredit.IsStaffApplicationRestricted(clinicNum)) {
				return false;
			}
			MsgBox.Show("CareCreditL","At this location, staff may not submit CareCredit applications for patients. The patient must apply directly with CareCredit.");
			return true;
		}

		private static bool IsEnabledShowMessage() {
			if(CareCredit.IsEnabled()) {
				return true;
			}
			MsgBox.Show("CareCreditL",CareCredit.NOT_CONFIGURED_MESSAGE);
			return false;
		}

		///<summary>Asks the OpenPMS API for the page (landing page QS, AP, LU, PR, RF or HM; service type C, L, R or A) and, with doShowPage, shows it.
		///Before asking, checks the merchant number the program can read itself, so a provider without one can be swapped for one who has (the API
		///checks it again). Returns the page, or null after telling the user why not.</summary>
		private static SystemCareCreditPage TryLaunchCareCreditPage(string landingPage,string serviceType,Patient patient,long provNum,long clinicNum,
			bool isProvOverride,string invoiceNumber=null,double purchaseAmt=0,double refundAmt=0,string noteMemo=null,string promoCode=null,
			double estimatedFeeAmt=0,long payNum=0,string merchantNum=null,bool doShowPage=true)
		{
			if(!IsEnabledShowMessage()) {
				return null;
			}
			if(string.IsNullOrEmpty(merchantNum)) {
				try {
					CareCredit.CheckMerchantNumber(clinicNum,provNum,isProvOverride);
				}
				catch(ODException oDException) {
					if(isProvOverride) {
						provNum=TryGetNewProvOrRegisterProv(provNum,clinicNum);
						if(provNum>-1) {//a new provider was selected
							return TryLaunchCareCreditPage(landingPage,serviceType,patient,provNum,clinicNum,isProvOverride,invoiceNumber,purchaseAmt,refundAmt,
								noteMemo,promoCode,estimatedFeeAmt,payNum:payNum,doShowPage:doShowPage);
						}
					}
					else {
						FriendlyException.Show(oDException.Message,oDException);
					}
					return null;
				}
			}
			SystemCareCreditPageRequest systemCareCreditPageRequest=ProgramLinkRules.GetCareCreditPageRequest(landingPage,serviceType,patient?.PatNum??0,
				clinicNum,provNum,isProvOverride,merchantNum,purchaseAmt,refundAmt,estimatedFeeAmt,invoiceNumber,noteMemo,promoCode,payNum);
			SystemCareCreditPage systemCareCreditPage=OpenPage(systemCareCreditPageRequest);
			if(systemCareCreditPage!=null && doShowPage) {
				ShowPage(systemCareCreditPage,patient);
			}
			return systemCareCreditPage;
		}

		///<summary>openCareCreditPage behind a progress window; null after telling the user why not.</summary>
		private static SystemCareCreditPage OpenPage(SystemCareCreditPageRequest systemCareCreditPageRequest) {
			if(!ProgramLinksL.TryRun(Lan.g("CareCreditL","Opening the CareCredit page..."),"Opening the CareCredit page",
				x => x.OpenCareCreditPage(systemCareCreditPageRequest),out SystemCareCreditPage systemCareCreditPage,out _))
			{
				return null;
			}
			if(systemCareCreditPage==null || !CareCredit.IsHostedPageUrl(systemCareCreditPage.PageUrl)) {
				MsgBox.Show("CareCreditL","The CareCredit page address is not on the hosted-page host set in CareCredit Setup.");
				return null;
			}
			return systemCareCreditPage;
		}

		///<summary>Shows a CareCredit hosted page in a non-modal window, or in the default browser when WebView2 isn't installed. The row is pulled back
		///through the API when the window closes (PullbackOnClose), and after that by the API's CareCreditResults job. Refuses any address that isn't on
		///the hosted-page host set in CareCredit Setup.</summary>
		public static void ShowPage(SystemCareCreditPage systemCareCreditPage,Patient patient=null) {
			if(systemCareCreditPage==null || string.IsNullOrEmpty(systemCareCreditPage.PageUrl)) {
				return;
			}
			string url=systemCareCreditPage.PageUrl;
			if(!CareCredit.IsHostedPageUrl(url)) {
				MsgBox.Show("CareCreditL","The CareCredit page address is not on the hosted-page host set in CareCredit Setup.");
				return;
			}
			if(!IsWebView2Available()) {
				try {
					SystemBrowser.Open(url);
				}
				catch(Exception ex) {
					FriendlyException.Show("Could not open the default browser.",ex);
				}
				return;
			}
			FormCareCreditWeb formCareCreditWeb=new FormCareCreditWeb(url,patient,systemCareCreditPage.CareCreditWebResponseNum);
			formCareCreditWeb.DoPullbackOnClose=true;
			formCareCreditWeb.Show();
		}

		///<summary>Called when a non-modal CareCredit window closes: asks the API, on a background thread, to pull the row back and apply the result
		///(patient fields, or the payment for a purchase finished in the window). Errors are logged, never shown; the API's job tries again.</summary>
		public static void PullbackOnClose(long careCreditWebResponseNum) {
			if(careCreditWebResponseNum<=0) {
				return;
			}
			ProgramLinksClient programLinksClient=ProgramLinksL.CreateClient();
			if(programLinksClient==null) {
				return;
			}
			ODThread odThread=new ODThread((o) => {
				try {
					programLinksClient.PullbackCareCreditResponse(careCreditWebResponseNum,isApplyingResults:true);
				}
				catch(ProgramLinkNotServedException ex) {
					Logger.WriteLine("Pullback when the window closed: "+ex.Message,LOG_FOLDER);
				}
				catch(ApiException ex) {
					ApiLog.Write("CareCredit pullback when the window closed, row "+careCreditWebResponseNum+": "+ex.ToLogLine());
				}
			});
			odThread.AddExceptionHandler((e) => Logger.WriteLine("Pullback when the window closed failed: "+e.GetType().Name,LOG_FOLDER));
			odThread.Name="CareCreditPullbackOnClose";
			odThread.Start();
		}

		///<summary>pullbackCareCreditResponse behind a progress window, for a window waiting on the result (the payment window, the CareCredit window).
		///Null after telling the user why not.</summary>
		public static SystemCareCreditResponse Pullback(long careCreditWebResponseNum,bool isApplyingResults) {
			if(!ProgramLinksL.TryRun(Lan.g("CareCreditL","Getting the CareCredit result..."),"Getting the CareCredit result",
				x => x.PullbackCareCreditResponse(careCreditWebResponseNum,isApplyingResults),out SystemCareCreditResponse systemCareCreditResponse,out _))
			{
				return null;
			}
			return systemCareCreditResponse;
		}

		private static bool IsWebView2Available() {
			try {
				return !string.IsNullOrEmpty(CoreWebView2Environment.GetAvailableBrowserVersionString());
			}
			catch(Exception ex) {
				ex.DoNothing();
				return false;
			}
		}

		///<summary>Tells the user that the provider has no Merchant Number and lets them select a different provider that has one.
		///Returns the selected provider, or -1 if the user cancels or no provider has a Merchant Number.</summary>
		private static long TryGetNewProvOrRegisterProv(long provNum,long clinicNum) {
			long provNumNew=-1;
			string msg=$"{Lan.g("CareCreditL","Provider")} '{Providers.GetAbbr(provNum)}' "
					+Lan.g("CareCreditL","does not have a usable Merchant Number.\r\nSelect a different provider?");
			if(!MsgBox.Show(MsgBoxButtons.OKCancel,msg,"CareCredit")) {
				return provNumNew;
			}
			List<Provider> listProvsWithOverrides=Providers.GetProvsWithCareCreditOverrides(clinicNum);
			if(listProvsWithOverrides.IsNullOrEmpty()) {
				MsgBox.Show("CareCreditL","No providers with CareCredit Merchant Numbers found.");
				return provNumNew;
			}
			FrmProviderPick frmProvPick=new FrmProviderPick(listProvsWithOverrides);
			frmProvPick.ShowDialog();
			if(!frmProvPick.IsDialogOK) {
				return provNumNew;
			}
			provNumNew=frmProvPick.ProvNumSelected;
			return provNumNew;
		}
	}
}
