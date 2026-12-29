// READS-L1 (docs/specs/api-quickbooks-online.md): QuickBooks Online Setup when the OpenPMS API makes the calls to Intuit: the same buttons, and no token on this computer.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Qbo;

namespace OpenPmsDental {
	public partial class FormQuickBooksOnlineSetup {
		///<summary>The server makes the calls. Also when it could not be asked: this computer then asks nobody.</summary>
		private bool _isByServer;
		///<summary>As the server told it; null when it could not be asked.</summary>
		private QuickBooksOnlineConnection? _quickBooksOnlineConnection;

		private void ReadConnection() {
			if(!QuickBooksOnlineCalls.IsOn()) {
				return;
			}
			ApiException? apiException=QuickBooksOnlineL.Run(Lan.g(this,"Asking for the connection..."),() => _quickBooksOnlineConnection=QuickBooksOnlineCalls.GetConnection());
			_isByServer=apiException!=null || _quickBooksOnlineConnection!=null;
			if(apiException!=null) {
				QuickBooksOnlineL.ShowRefusal(this,apiException);
			}
		}

		private bool IsConnected() {
			return _isByServer ? _quickBooksOnlineConnection?.State==QuickBooksOnlineCalls.StateConnected : _qboSettings.IsConnected;
		}

		///<summary>There is a connection to give back, also one that Intuit no longer takes.</summary>
		private bool HasConnection() {
			return _isByServer ? IsConnected() || _quickBooksOnlineConnection?.State==QuickBooksOnlineCalls.StateNeedsReconnect : _qboSettings.HasRefreshToken;
		}

		private string GetStatusByServer() {
			if(_quickBooksOnlineConnection==null) {
				return Lan.g(this,"Not known: the OpenPMS API did not answer.");
			}
			if(!HasConnection()) {
				return Lan.g(this,"Not connected");
			}
			if(!IsConnected()) {
				return Lan.g(this,"Needs reconnecting");
			}
			string companyName=_quickBooksOnlineConnection.CompanyName??"";
			string text=Lan.g(this,"Connected to")+" "+(companyName=="" ? Lan.g(this,"a QuickBooks Online company") : companyName);
			if(_quickBooksOnlineConnection.ExpiresAt!=null) {
				text+=" ("+Lan.g(this,"valid until")+" "+_quickBooksOnlineConnection.ExpiresAt.Value.LocalDateTime.ToShortDateString()+")";
			}
			return text;
		}

		private void GetListsByServer() {
			QuickBooksOnlineLists? quickBooksOnlineLists=null;
			ApiException? apiException=QuickBooksOnlineL.Run(Lan.g(this,"Loading from QuickBooks Online..."),() => quickBooksOnlineLists=QuickBooksOnlineCalls.GetLists());
			if(apiException!=null) {
				if(apiException.Code==QuickBooksOnlineCalls.CodeReconnectNeeded && _quickBooksOnlineConnection!=null) {
					_quickBooksOnlineConnection.State=QuickBooksOnlineCalls.StateNeedsReconnect;
					FillStatus();
					EnableOrDisableControls();
				}
				QuickBooksOnlineL.ShowRefusal(this,apiException);
				FillAllListBoxes();
				return;
			}
			_listDepositAccountsAvailable=QuickBooksOnlineCalls.ToAccounts(quickBooksOnlineLists!.DepositAccounts);
			_listIncomeAccountsAvailable=QuickBooksOnlineCalls.ToAccounts(quickBooksOnlineLists.IncomeAccounts);
			_listClassRefsAvailable=QuickBooksOnlineCalls.ToClassRefs(quickBooksOnlineLists.Classes);
			_hasQboError=false;
			FillAllListBoxes();
		}

		///<summary>Connects with the settings that were just saved.</summary>
		private void ConnectByServer() {
			QboAuthRequest? qboAuthRequest=null;
			ApiException? apiException=QuickBooksOnlineL.Run(Lan.g(this,"Connecting to QuickBooks Online..."),
				() => qboAuthRequest=QuickBooksOnlineCalls.StartSignIn(_qboSettings.Environment,_qboSettings.ClientId));
			if(apiException!=null) {
				QuickBooksOnlineL.ShowRefusal(this,apiException);
				return;
			}
			QboAuthorizationResult? qboAuthorizationResult=AskIntuit(qboAuthRequest!,isByServer:true);
			if(qboAuthorizationResult!=null) {
				try {
					qboAuthorizationResult.Validate(qboAuthRequest!);
				}
				catch(QboAuthException ex) {
					MessageBox.Show(this,ex.Message,Lan.g(this,"QuickBooks Online"));
					qboAuthorizationResult=null;
				}
			}
			if(qboAuthorizationResult==null) {
				GiveBackSignIn(qboAuthRequest!);
				return;
			}
			QuickBooksOnlineConnection? quickBooksOnlineConnection=null;
			string otherCompany="";
			bool isOtherCompany=false;
			while(true) {
				apiException=QuickBooksOnlineL.Run(Lan.g(this,"Connecting to QuickBooks Online..."),
					() => quickBooksOnlineConnection=QuickBooksOnlineCalls.CompleteSignIn(qboAuthRequest!,qboAuthorizationResult,isOtherCompany,out otherCompany));
				if(apiException!=null) {
					QuickBooksOnlineL.ShowRefusal(this,apiException);
					return;
				}
				if(quickBooksOnlineConnection!=null) {
					break;
				}
				string text=Lan.g(this,"This connects a different QuickBooks Online company. The saved deposit accounts, income accounts "
					+"and classes belong to the previous company and will be cleared. Continue?");
				if(MessageBox.Show(this,(otherCompany=="" ? "" : otherCompany+"\r\n\r\n")+text,Lan.g(this,"QuickBooks Online"),MessageBoxButtons.YesNo)!=DialogResult.Yes) {
					GiveBackSignIn(qboAuthRequest!);
					return;
				}
				isOtherCompany=true;
			}
			_quickBooksOnlineConnection=quickBooksOnlineConnection;
			SetupListsL.SetInvalid(InvalidType.Programs);
			_qboSettings=QboSettings.Load();
			if(isOtherCompany) {
				_listDepositAccountsInOD.Clear();
				_listIncomeAccountsInOD.Clear();
				_listClassRefsInOD.Clear();
			}
			FillConnectionFields();
			EnableOrDisableControls();
			GetAccountsAndClassRefsFromQuickBooksOnline();
		}

		private void GiveBackSignIn(QboAuthRequest qboAuthRequest) {
			QuickBooksOnlineL.Run(Lan.g(this,"Please wait..."),() => QuickBooksOnlineCalls.CancelSignIn(qboAuthRequest));
		}

		private void DisconnectByServer() {
			bool isRevoked=true;
			ApiException? apiException=QuickBooksOnlineL.Run(Lan.g(this,"Disconnecting..."),() => isRevoked=QuickBooksOnlineCalls.Disconnect());
			if(apiException!=null) {
				QuickBooksOnlineL.ShowRefusal(this,apiException);
				return;
			}
			_quickBooksOnlineConnection=new QuickBooksOnlineConnection { State="NotConnected",Environment=_quickBooksOnlineConnection?.Environment??"" };
			SetupListsL.SetInvalid(InvalidType.Programs);
			if(!isRevoked) {
				MsgBox.Show(this,"QuickBooks Online is disconnected here. Intuit did not confirm it: if the app is still listed in QuickBooks Online under Apps, disconnect it there, too.");
			}
		}
	}
}
