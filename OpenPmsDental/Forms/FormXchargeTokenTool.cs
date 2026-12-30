using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.SetupLists;
using OpenPmsDentalBusiness.VendorDirect;

namespace OpenPmsDental {
	public partial class FormXchargeTokenTool:FormODBase {
		///<summary>The invalid cards of the last check, as in the grid.</summary>
		private List<XChargeCheckCard> _listCreditCards=new List<XChargeCheckCard>();

		public FormXchargeTokenTool() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormXchargeTokenTool_Load(object sender,EventArgs e) {
			Program program=Programs.GetCur(ProgramName.Xcharge);
			if(program==null || !program.Enabled) {
				MsgBox.Show(this,"X-Charge program link is not set up.");
				DialogResult=DialogResult.Cancel;
				return;
			}
			string path=Programs.GetProgramPath(program);
			if(!File.Exists(path)) {
				MsgBox.Show(this,"X-Charge path is not valid.");
				DialogResult=DialogResult.Cancel;
				return;
			}
			//In order for X-Charge to be enabled, the enabled flag must be set and there must be a valid Username, Password, and PaymentType
			//If clinics are enabled, the Username, Password, and PaymentType fields are allowed to be blank/invalid for any clinic not using X-Charge
			//Therefore, we will validate the credentials and payment type using FormOpenDental.ClinicNum
			string paymentType=ProgramProperties.GetPropVal(program.ProgramNum,"PaymentType",Clinics.ClinicNum);
			List<Def> _listDefsPayTypes=Defs.GetDefsForCategory(DefCat.PaymentTypes,true).FindAll(x => x.DefNum.ToString()==paymentType);//should be a list of 0 or 1
			string userName=ProgramProperties.GetPropVal(program.ProgramNum,"Username",Clinics.ClinicNum);
			bool hasPassword=ProgramLinkCredentialCalls.IsNotTold(program.ProgramNum,"Password",Clinics.ClinicNum)
				|| !string.IsNullOrEmpty(ProgramProperties.GetPropVal(program.ProgramNum,"Password",Clinics.ClinicNum));
			if(string.IsNullOrEmpty(userName) || !hasPassword || _listDefsPayTypes.Count<1) {
				MsgBox.Show(this,"X-Charge username, password, or payment type for this clinic is invalid.");
				DialogResult=DialogResult.Cancel;
				return;
			}
			if(!TryGetCards(out _)) {
				DialogResult=DialogResult.Cancel;
			}
		}

		///<summary>The cards that X-Charge holds, with their count on the window. False: the user was told why there is no list.</summary>
		private bool TryGetCards(out List<XChargeCheckCard> listCards) {
			List<XChargeCheckCard> listCardsRead=null;
			listCards=null;
			if(!TryRead(() => listCardsRead=XChargeTokenCheck.GetCards())) {
				return false;
			}
			listCards=listCardsRead;
			textTotal.Text=listCards.Count.ToString();
			textVerified.Text="0";
			textInvalid.Text="0";
			if(listCards.Count==0) {
				MsgBox.Show(this,"There are no credit cards with stored X-Charge tokens in the database.");
			}
			return true;
		}

		///<summary>Away from the window's thread. False: the user was told why there is no answer.</summary>
		private bool TryRead(Action actionRead) {
			ApiException apiException=null;
			ProgressWin progressWin=new ProgressWin();
			progressWin.ShowCancelButton=false;//seconds at most
			progressWin.StartingMessage=Lan.g(this,"Reading the saved cards...");
			progressWin.ActionMain=() => {
				try {
					actionRead();
				}
				catch(ApiException ex) {//caught here: ProgressWin throws the inner exception in its place
					apiException=ex;
				}
			};
			progressWin.ShowDialog();
			if(apiException!=null) {
				ApiLog.Write("X-Charge token tool: the cards were not read: "+apiException.ToLogLine());
				MsgBox.Show(Lan.g(this,"The saved cards could not be read:")+" "+SetupListRefusal.GetText(apiException));
				return false;
			}
			return true;
		}

		private void FillGrid() {
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			GridColumn col=new GridColumn(Lan.g("FormXChargeTest","PatNum"),80);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("FormXChargeTest","First"),120);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("FormXChargeTest","Last"),120);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("FormXChargeTest","CCNumberMasked"),150);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("FormXChargeTest","Exp"),50);
			gridMain.Columns.Add(col);
			bool isTokenShown=_listCreditCards.Any(x => x.Token!=null);//the OpenPMS API's list has none: a token is for the question to X-Charge only
			if(isTokenShown) {
				col=new GridColumn(Lan.g("FormXChargeTest","Token"),100);
				gridMain.Columns.Add(col);
			}
			gridMain.ListGridRows.Clear();
			GridRow row;
			for(int i=0;i<_listCreditCards.Count;i++) {
				row=new GridRow();
				row.Cells.Add(_listCreditCards[i].PatNum.ToString());
				row.Cells.Add(_listCreditCards[i].FName);
				row.Cells.Add(_listCreditCards[i].LName);
				string ccNum=CardNumberMask.Mask(_listCreditCards[i].CCNumberMasked);
				row.Cells.Add(ccNum);
				row.Cells.Add(_listCreditCards[i].CCExpiration.ToString("MMyy"));
				if(isTokenShown) {
					row.Cells.Add(_listCreditCards[i].Token);
				}
				row.Tag=_listCreditCards[i];
				gridMain.ListGridRows.Add(row);
			}
			gridMain.EndUpdate();
		}

		///<summary>Asks X-Charge for each card, off this window's thread, and shows the invalid ones. A check that stops shows those it found until then, and never one that it did not reach.</summary>
		private void CheckCards(List<XChargeCheckCard> listCards) {
			Program program=Programs.GetCur(ProgramName.Xcharge);
			string path=Programs.GetProgramPath(program);
			long clinicNum=Clinics.ClinicNum;
			bool isPasswordToAskFor=ProgramLinkCredentialCalls.IsNotTold(program.ProgramNum,"Password",clinicNum);
			XChargeCheckResult xChargeCheckResult=new XChargeCheckResult();
			Exception exceptionStopped=null;
			ProgressWin progressWin=new ProgressWin();
			progressWin.StartingMessage=Lan.g(this,"Asking X-Charge for each card...");
			progressWin.ActionMain=() => {
				try {
					XChargeTokenCheck.Run(listCards,(xChargeCheckCard,token) => {
						if(isPasswordToAskFor) {//for each card anew: the OpenPMS API's answer is for this one start of X-Charge
							ProgramLinkCredentials programLinkCredentials=ProgramLinkCredentialCalls.Show(program.ProgramNum,clinicNum,creditCardNum:xChargeCheckCard.CreditCardNum);
							return AskXCharge(path,programLinkCredentials.UserName,programLinkCredentials.Password,token);
						}
						return AskXCharge(path,ProgramProperties.GetPropVal(program.ProgramNum,"Username",clinicNum),
							CodeBase.MiscUtils.Decrypt(ProgramProperties.GetPropVal(program.ProgramNum,"Password",clinicNum)),token);
					},xChargeCheckResult,progressWin.CancellationToken,
						countDone => ODEvent.Fire(ODEventType.ProgressBar,Lans.g(nameof(FormXchargeTokenTool),"Cards checked:")+" "+countDone+" / "+listCards.Count));
				}
				catch(OperationCanceledException) {
					return;//the user knows
				}
				catch(Exception ex) when(ex is ApiException || ex is IOException || ex is UnauthorizedAccessException || ex is System.ComponentModel.Win32Exception) {
					exceptionStopped=ex;
				}
			};
			progressWin.ShowDialog();
			if(progressWin.IsCancelled) {//X-Charge may still be at the last card, so nothing of this check is taken
				return;
			}
			_listCreditCards=xChargeCheckResult.ListInvalid;
			textVerified.Text=xChargeCheckResult.CountVerified.ToString();
			textInvalid.Text=_listCreditCards.Count.ToString();
			FillGrid();
			if(exceptionStopped!=null) {
				int countChecked=xChargeCheckResult.CountVerified+_listCreditCards.Count;
				ApiLog.Write("X-Charge token tool: stopped after "+countChecked+" of "+listCards.Count+" cards: "+((exceptionStopped as ApiException)?.ToLogLine()??exceptionStopped.GetType().Name));
				string reason=exceptionStopped is ApiException apiException ? SetupListRefusal.GetText(apiException) : exceptionStopped.Message;
				MsgBox.Show(Lan.g(this,"The check stopped. Cards checked:")+" "+countChecked+" / "+listCards.Count+".\r\n"+reason);
				return;
			}
			if(_listCreditCards.Count==0) {
				MsgBox.Show(this,"There are no invalid tokens in the database.");
			}
		}

		///<summary>What X-Charge writes about the card that it holds under the token. Not on the window's thread: waits until X-Charge has closed.</summary>
		private static List<string> AskXCharge(string path,string userName,string password,string token) {
			string resultFile=PrefC.GetRandomTempFile("txt");
			File.Delete(resultFile);//delete the old result file.
			ProcessStartInfo processStartInfo=new ProcessStartInfo(path);
			processStartInfo.UseShellExecute=true;//Through the shell, the .NET Framework default (the .NET default is false).
			processStartInfo.Arguments+="/TRANSACTIONTYPE:ARCHIVEVAULTQUERY ";
			processStartInfo.Arguments+="/XCACCOUNTID:"+token+" ";
			processStartInfo.Arguments+="/RESULTFILE:\""+resultFile+"\" ";
			processStartInfo.Arguments+="/USERID:"+userName+" ";
			processStartInfo.Arguments+="/PASSWORD:"+password+" ";
			processStartInfo.Arguments+="/AUTOPROCESS ";
			processStartInfo.Arguments+="/AUTOCLOSE ";
			processStartInfo.Arguments+="/NORESULTDIALOG ";
			try {
				using(Process process=new Process()) {
					process.StartInfo=processStartInfo;
					process.Start();
					process.WaitForExit();
				}
				Thread.Sleep(200);//Wait 2/10 second to give time for file to be created.
				return File.ReadAllLines(resultFile).ToList();
			}
			finally {
				ODException.SwallowAnyException(() => File.Delete(resultFile));//it has the last digits of the card
			}
		}

		private void gridMain_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			XChargeCheckCard creditCard=(XChargeCheckCard)gridMain.ListGridRows[e.Row].Tag;
			using FormCreditCardManage formCreditCardManage=new FormCreditCardManage(Patients.GetPat(creditCard.PatNum));
			formCreditCardManage.ShowDialog();
			int totalCCs=PIn.Int(textTotal.Text);
			int invalidCCs=PIn.Int(textInvalid.Text);
			HashSet<long> hashSetCreditCardNums=null;
			if(!TryRead(() => hashSetCreditCardNums=XChargeTokenCheck.GetNumsOfPatient(creditCard.PatNum))) {
				return;//it was shown, and the list stays as the check left it
			}
			gridMain.BeginUpdate();
			for(int i=gridMain.ListGridRows.Count-1;i>-1;i--) {//loop through backwards and remove any cards that are no longer in the list
				XChargeCheckCard creditCardGrid=(XChargeCheckCard)gridMain.ListGridRows[i].Tag;
				if(creditCard.PatNum!=creditCardGrid.PatNum) {
					continue;
				}
				if(!hashSetCreditCardNums.Contains(creditCardGrid.CreditCardNum)) {//this row is one of the cards for the patient
					//if the card is no longer in the list of cards for the patient, it must have been deleted from FormCreditCardManage, remove from grid
					gridMain.ListGridRows.RemoveAt(i);
					_listCreditCards.RemoveAt(i);//so the list and grid contain the same number of items
					//Valid cards may have been deleted as well, but we only maintain the count of invalids changing.
					//Valid card count and total card count will be refreshed if/when the user presses the Check button again.
					totalCCs--;//update total card count
					invalidCCs--;//update invalid count
				}
			}
			gridMain.EndUpdate();
			textTotal.Text=totalCCs.ToString();
			textInvalid.Text=invalidCCs.ToString();
		}

		private void butCheck_Click(object sender,EventArgs e) {
			gridMain.BeginUpdate();
			gridMain.ListGridRows.Clear();
			gridMain.EndUpdate();
			_listCreditCards=new List<XChargeCheckCard>();
			if(TryGetCards(out List<XChargeCheckCard> listCards) && listCards.Count>0) {
				CheckCards(listCards);
			}
		}
	}
}