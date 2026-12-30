// READS-PAYMENTS, piece P3 (docs/port-notes/READS-PAYMENTS.md): Edit Credit Card read through the OpenPMS API: from the answer of the window that opened it, or by a question of its own in the background.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDental {
	public partial class FormCreditCardEdit {
		private ApiDialog<ApiListQuestion,SavedCards>? _apiDialog;
		///<summary>The patient's cards and payment plans. Null while they are read from the database, and until the answer is there.</summary>
		public SavedCards? SavedCardsRead { get; set; }

		///<summary>False: the window can be filled now.</summary>
		private bool Reads_Open() {
			if(!LedgerL.IsReadThroughApi || SavedCardsRead!=null) {
				return false;
			}
			_apiDialog=new ApiDialog<ApiListQuestion,SavedCards>(this,butSave.Parent!,LayoutManager,"Edit Credit Card",SavedCards.Read,Reads_Fill,() => SavedCardsRead=_apiDialog!.Data,
				Lan.g(this,"The card cannot be shown now."),Lan.g(this,"The card has been deleted."));
			_apiDialog.Ask(SavedCards.Ask(_patient.PatNum));
			return true;
		}

		private bool Reads_Fill() {
			SavedCardsRead=_apiDialog!.Data;
			Fill();
			return true;
		}

		///<summary>The card is read and saved through the API: then the API tells the card company of a change or a deletion too, and only X-Charge is asked from here, with the token of this one card.</summary>
		private bool Reads_IsWhole => SavedCardsRead!=null && LedgerCalls.IsOn();

		///<summary>For one start of X-Charge, asked for each time and kept nowhere: with the saves through the API the password and the card's token are the answer to one question. True: go on. False: X-Charge
		///doesn't hold the card. Null: there is no login, and staff know.</summary>
		private bool? GetXChargeLogin(OpenPmsDentalBusiness.Program program,out string userName,out string password,out string token) {
			if(!Reads_IsWhole) {
				userName=ProgramProperties.GetPropVal(program.ProgramNum,"Username",Clinics.ClinicNum);
				password=CodeBase.MiscUtils.Decrypt(ProgramProperties.GetPropVal(program.ProgramNum,"Password",Clinics.ClinicNum));
				token=CreditCardCur.XChargeToken;
				return true;
			}
			ProgramLinkCredentials? programLinkCredentials=ProgramLinkCredentialsL.ShowForCard(program,Clinics.ClinicNum,_creditCard.CreditCardNum,out bool isNotHeld);
			userName=programLinkCredentials?.UserName??"";
			password=programLinkCredentials?.Password??"";
			token=programLinkCredentials?.CardToken??"";
			if(programLinkCredentials==null) {
				return isNotHeld ? false : (bool?)null;
			}
			if(token=="") {
				MsgBox.Show(this,"The OpenPMS API did not say which card X-Charge has to look for. The card stays as it was.");
				return null;
			}
			return true;
		}

		///<summary>Has the API ask the card company. True: done, here too. False: the card stays as it was, and staff know. Null: the company did not do it, and staff want it done here all the same.</summary>
		private bool? AskCardCompany(bool isServed,Action actionAtProcessor,bool isAskedWhenRefused,string question) {
			string company=CardListText.GetCompanyName(CreditCardCur.CCSource.ToString());
			string reason=Lan.g(this,"The OpenPMS API does not ask this card company about saved cards:")+" "+company;
			if(isServed) {
				ApiException? apiExceptionProcessor=null;
				bool isAnswered=LedgerL.TrySave(this,() => {
					try {
						actionAtProcessor();
					}
					catch(ApiException ex) when(CreditCardSaves.IsOfProcessor(ex)) {
						apiExceptionProcessor=ex;
					}
				});
				if(!isAnswered) {
					return false;
				}
				if(apiExceptionProcessor==null) {
					return true;
				}
				reason=company+": "+LedgerCalls.GetUserText(apiExceptionProcessor);
				if(apiExceptionProcessor.Code==CreditCardSaves.CodeProcessorRefused && !isAskedWhenRefused) {
					MessageBox.Show(this,reason);
					return false;
				}
			}
			return MessageBox.Show(this,reason+"\r\n\r\n"+question,"",MessageBoxButtons.YesNo)==DialogResult.Yes ? (bool?)null : false;
		}

		private bool IsWebProcessorInUse() {
			return CreditCardSaves.IsOfWebProcessor(CreditCardCur) && (_isEdgeExpressEnabled || _isXChargeEnabled);
		}

		///<summary>Delete. As without the API nobody is asked while another saved card has the same token.</summary>
		private void DeleteThroughApi() {
			bool isShared=SavedCardsRead!.IsTokenShared(CreditCardCur);
			if(!isShared && SavedCardsRead.IsHeldByXCharge(CreditCardCur) && (_isEdgeExpressEnabled || _isXChargeEnabled) && !DeleteXChargeAlias()) {
				return;
			}
			if(!isShared && (CreditCardSaves.IsOfPaySimple(CreditCardCur) || IsWebProcessorInUse())) {
				bool? isDeleted=AskCardCompany(CreditCardSaves.CanDeleteAtProcessor(CreditCardCur),() => CreditCardSaves.DeleteAtProcessor(CreditCardCur),isAskedWhenRefused:false,
					Lan.g(this,"Do you still want to delete the card from ")+PrefC.GetString(PrefName.SoftwareName)+"?");
				if(isDeleted!=null) {
					if(isDeleted.Value) {
						DialogResult=DialogResult.OK;
					}
					return;
				}
			}
			if(LedgerL.TrySave(this,() => CreditCardSaves.Delete(CreditCardCur))) {
				DialogResult=DialogResult.OK;
			}
		}

		///<summary>Before a card with another expiration is saved. True: the API has told the card company and saved the card. False: the card stays as it was, and staff know. Null: go on with the save.</summary>
		private bool? ChangeAtCardCompany() {
			if(SavedCardsRead!.IsHeldByXCharge(CreditCardCur) && _isXChargeEnabled) {
				return ChangeXChargeAlias() ? (bool?)null : false;
			}
			if(!IsWebProcessorInUse()) {
				return null;
			}
			//The next charge can be refused when only the card here has the new expiration.
			return AskCardCompany(!_isDuplicate && CreditCardSaves.CanChangeAtProcessor(CreditCardCur),() => CreditCardSaves.Update(CreditCardCur,_creditCard,_hashSetAnswered,LedgerL.Ask,isAtProcessor:true),
				isAskedWhenRefused:true,Lan.g(this,"The card company does not have the new expiration, so the next charge may be refused. Change the card here all the same?"));
		}

		///<summary>With the reads through the API and the saves to the database, as only the trial of the reads has it: the card's own row is read for its tokens. False when the card is gone, which is said.</summary>
		private bool Reads_LoadTokens() {
			if(SavedCardsRead==null || !SavedCardsRead.HasToken(CreditCardCur)) {
				return true;
			}
			CreditCard? creditCard=CreditCards.GetOne(CreditCardCur.CreditCardNum);//FALLBACK until showCreditCardXChargeToken is for whoever may change a card, and AtProcessor is said for the cards of every company
			if(creditCard==null) {
				MsgBox.Show(this,"This card no longer exists.");
				return false;
			}
			CreditCardCur.XChargeToken=creditCard.XChargeToken;
			CreditCardCur.PayConnectToken=creditCard.PayConnectToken;
			CreditCardCur.PayConnectTokenExp=creditCard.PayConnectTokenExp;
			CreditCardCur.PaySimpleToken=creditCard.PaySimpleToken;
			return true;
		}
	}
}
