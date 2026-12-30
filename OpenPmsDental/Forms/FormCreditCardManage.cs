using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.VendorDirect;
using System.Text.RegularExpressions;
using OpenPmsDental.Bridges;
using CodeBase;
using System.Text;
using System.Globalization;

namespace OpenPmsDental {
	public partial class FormCreditCardManage:FormODBase {
		private Patient _patient;
		private List<CreditCard> _listCreditCards;

		public FormCreditCardManage(Patient patient) {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
			_patient=patient;
		}
		
		private void FormCreditCardManage_Load(object sender,EventArgs e) {
			FillGrid();
		}

		private void FillGrid() {
			if(Reads_Ask()) {
				return;
			}
			_listCreditCards=CreditCards.Refresh(_patient.PatNum);
			FillRows();
		}

		private void FillRows() {
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			gridMain.Columns.Add(new GridColumn("Card Number",125));
			if(PrefC.HasClinicsEnabled) {
				gridMain.Columns.Add(new GridColumn("Clinic",64,HorizontalAlignment.Center));
			}
			gridMain.Columns.Add(new GridColumn("Start Date",73,HorizontalAlignment.Center));
			gridMain.Columns.Add(new GridColumn("Stop Date",73,HorizontalAlignment.Center));
			gridMain.Columns.Add(new GridColumn("Amount",64));
			gridMain.Columns.Add(new GridColumn("Charge Frequency",139));
			gridMain.Columns.Add(new GridColumn("Pay Plan",70,HorizontalAlignment.Center));
			if(Programs.IsEnabled(ProgramName.EdgeExpress)) {
				gridMain.Columns.Add(new GridColumn("Global Payments V1",121,HorizontalAlignment.Center));
			}
			if(Programs.IsEnabled(ProgramName.MeetInTheCloud)) {//25.4: cards saved through Global Payments V2.
				gridMain.Columns.Add(new GridColumn("Global Payments V2",121,HorizontalAlignment.Center));
			}
			if(Programs.IsEnabled(ProgramName.Xcharge)) {
				gridMain.Columns.Add(new GridColumn("X-Charge",70,HorizontalAlignment.Center));
			}
			if(Programs.IsEnabled(ProgramName.PayConnect)) {
				gridMain.Columns.Add(new GridColumn("PayConnect",85,HorizontalAlignment.Center));
			}
			if(Programs.IsEnabled(ProgramName.PaySimple)) {
				gridMain.Columns.Add(new GridColumn("PaySimple",80,HorizontalAlignment.Center));
				gridMain.Columns.Add(new GridColumn("ACH",40,HorizontalAlignment.Center));
			}
			if(PrefC.HasOnlinePaymentEnabled(out ProgramName programNameForPayments)) {
				if(programNameForPayments.In(ProgramName.Xcharge,ProgramName.EdgeExpress)) {
					gridMain.Columns.Add(new GridColumn("XWeb",45,HorizontalAlignment.Center));
				}
				else {
					gridMain.Columns.Add(new GridColumn("PayConnect\r\nPortal",85,HorizontalAlignment.Center));
				}
			}
			gridMain.Columns.Add(new GridColumn("Recurring\r\nActive",70,HorizontalAlignment.Center));
			gridMain.HScrollVisible=false;
			gridMain.Columns[gridMain.Columns.Count-1].IsWidthDynamic=true;
			if(gridMain.Columns.Sum(x => x.ColWidth) > gridMain.Width) {
				gridMain.Columns[gridMain.Columns.Count-1].IsWidthDynamic=false;
				gridMain.HScrollVisible=true;
			}
			gridMain.ListGridRows.Clear();
			GridRow row;
			for(int i=0;i<_listCreditCards.Count;i++) {
				CreditCard creditCard=_listCreditCards[i];
				//_listCreditCards is filled / displayed in descending order. 
				if(creditCard.ItemOrder!=(_listCreditCards.Count-1-i)) {
					creditCard.ItemOrder=(_listCreditCards.Count-1-i);
					if(!LedgerCalls.IsOn()) {//MA-ROUTE-LEDGER: the API keeps the order with each save, and showing the list writes nothing
						CreditCards.Update(creditCard);
					}
				}
				row=new GridRow();
				string strCardNum=CardNumberMask.Mask(creditCard.CCNumberMasked);
				row.Cells.Add(strCardNum);//1: Card Number
				if(PrefC.HasClinicsEnabled) {
					string abbrCardClinic=Clinics.GetAbbr(creditCard.ClinicNum);
					row.Cells.Add(abbrCardClinic);//2: Clinic Abbreviation
				}
				//Add Start Date for recurring charge
				if(!CreditCards.IsRecurring(creditCard)) {
					row.Cells.Add("");//3: Start Date
					row.Cells.Add("");//4: Stop Date
					row.Cells.Add("");//5: Charge amount
					row.Cells.Add("");//6: Charge frequency
					row.Cells.Add("");//7: PayPlam
				}
				else {
					row.Cells.Add(creditCard.DateStart.ToShortDateString());//2: Start Date
					if(creditCard.DateStop.Year<1880) {
						row.Cells.Add("");//4: Stop Date
					}
					else {
						row.Cells.Add(creditCard.DateStop.ToShortDateString());//4: Stop Date
					}
					row.Cells.Add(creditCard.ChargeAmt.ToStringNetFx());//5: Charge amount
					row.Cells.Add(CreditCards.GetHumanReadableFrequency(creditCard.ChargeFrequency));//6: Charge frequency
					row.Cells.Add(creditCard.PayPlanNum!=0 ? "X" : "");//7: PayPlan
				}
				if(Programs.IsEnabled(ProgramName.EdgeExpress)) {
					if(HasXChargeToken(creditCard) 
						&& (creditCard.CCSource==CreditCardSource.EdgeExpressCNP || creditCard.CCSource==CreditCardSource.EdgeExpressRCM || creditCard.CCSource==CreditCardSource.EdgeExpressPaymentPortal)) 
					{
						row.Cells.Add("X");
					}
					else {
						row.Cells.Add("");
					}
				}
				if(Programs.IsEnabled(ProgramName.MeetInTheCloud)) {
					row.Cells.Add(HasXChargeToken(creditCard) && creditCard.CCSource==CreditCardSource.MeetInTheCloudTerminal ? "X" : "");
				}
				if(Programs.IsEnabled(ProgramName.Xcharge)) {
					if(HasXChargeToken(creditCard) && !creditCard.IsXWeb() && creditCard.CCSource==CreditCardSource.XServer) {
						row.Cells.Add("X");
					}
					else {
						row.Cells.Add("");
					}
				}
				if(Programs.IsEnabled(ProgramName.PayConnect)) {
					row.Cells.Add(HasPayConnectToken(creditCard) && !creditCard.IsPayConnectPortal() ? "X" : "");
				}
				if(Programs.IsEnabled(ProgramName.PaySimple)) {
					row.Cells.Add(HasPaySimpleToken(creditCard) ? "X" : "");
					row.Cells.Add(creditCard.IsPaySimpleACH() ? "X" : "");
				}
				if(PrefC.HasOnlinePaymentEnabled(out programNameForPayments)) {
					if(programNameForPayments.In(ProgramName.Xcharge,ProgramName.EdgeExpress)) {
						row.Cells.Add(HasXChargeToken(creditCard) && creditCard.IsXWeb() ? "X" : "");
					}
					else {//PayConnectPortal
						row.Cells.Add(HasPayConnectToken(creditCard) && creditCard.IsPayConnectPortal() ? "X" : "");
					}
				}
				row.Cells.Add(creditCard.IsRecurringActive?"X":"");
				row.Tag=creditCard;
				gridMain.ListGridRows.Add(row);
			}
			gridMain.EndUpdate();
		}

		private void gridMain_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			using FormCreditCardEdit formCreditCardEdit=new FormCreditCardEdit(_patient);
			formCreditCardEdit.CreditCardCur=(CreditCard)gridMain.ListGridRows[e.Row].Tag;
			if(Reads_Edit(formCreditCardEdit)) {
				return;
			}
			formCreditCardEdit.ShowDialog();
			FillGrid();
			if(gridMain.ListGridRows.Count>0) {//could have deleted the only CC, make sure there's at least one row
				int idxCreditCard=gridMain.ListGridRows.OfType<GridRow>().ToList().FindIndex(x => ((CreditCard)x.Tag).CreditCardNum==formCreditCardEdit.CreditCardCur.CreditCardNum);
				gridMain.SetSelected(Math.Max(0,idxCreditCard),true);
			}
		}

		private void butReuseCard_Click(object sender,EventArgs e) {
			int selectedIndex=gridMain.GetSelectedIndex();
			if(selectedIndex==-1) {//If None Selected call butAddCard
				MsgBox.Show("Please select a credit card to reuse.");
				return;
			}
			CreditCard creditCard=(CreditCard)gridMain.ListGridRows[selectedIndex].Tag;
			bool isRecurring=CreditCards.IsRecurring(creditCard);
			FormCreditCardEdit formCreditCardEdit;
			if(isRecurring) {//If selected HAS recurring charge, assign to FormCreditCardEdit.CreditCardCur, and create new card
				formCreditCardEdit=new FormCreditCardEdit(_patient,true);
				//Clear out authorized charge values
				CreditCard creditCardTemp=creditCardTemp=creditCard.Copy();
				creditCardTemp.PayPlanNum=0;
				creditCardTemp.ChargeAmt=0;
				creditCardTemp.DateStart=DateTime.MinValue;
				creditCardTemp.DateStop=DateTime.MinValue;
				creditCardTemp.ChargeFrequency="";
				creditCardTemp.ItemOrder=_listCreditCards.Max(x => x.ItemOrder)+1;
				formCreditCardEdit.CreditCardCur=creditCardTemp;
			}
			else {//If selected DOES NOT have recurring charge, act like the cell was double clicked
				//If the card is not a recurring charge, the card will be updated to have a recurring charge. FormCreditCardEdit will be called with isDuplicate set to false.
				formCreditCardEdit=new FormCreditCardEdit(_patient);
				formCreditCardEdit.CreditCardCur=creditCard;
			}
			if(Reads_Edit(formCreditCardEdit)) {
				formCreditCardEdit.Dispose();
				return;
			}
			formCreditCardEdit.ShowDialog();
			FillGrid();
			if(gridMain.ListGridRows.Count>0) {//could have deleted the only CC, make sure there's at least one row
				int idxCreditCard=gridMain.ListGridRows.OfType<GridRow>().ToList().FindIndex(x => ((CreditCard)x.Tag).CreditCardNum==formCreditCardEdit.CreditCardCur.CreditCardNum);
				gridMain.SetSelected(Math.Max(0,idxCreditCard),true);
			}
			formCreditCardEdit.Dispose();
		}

		private void butAdd_Click(object sender,EventArgs e) {
			if(PrefC.GetBool(PrefName.StoreCCnumbers)) {
				return;
			}
			bool hasEdgeExpress=false;
			bool hasXCharge=false;
			bool hasPayConnect=false;
			bool hasPaySimple=false;
			Dictionary<string,int> dictionaryEnabledProcessors=new Dictionary<string,int>();
			int idx=0;
			#region check if pay prog is enabled
			bool isEnabled(ProgramName programName,string preventPropName) {
				bool hasPreventCreditCardAdd=PIn.Bool(ProgramProperties.GetPropVal(Programs.GetCur(programName).ProgramNum,preventPropName,Clinics.ClinicNum));
				return Programs.IsEnabled(programName) && !hasPreventCreditCardAdd;
			}
			#endregion
			if(isEnabled(ProgramName.EdgeExpress,ProgramProperties.PropertyDescs.EdgeExpress.PreventSavingNewCC)) {
				dictionaryEnabledProcessors["Global Payments V1"]=idx++;//EdgeExpress, renamed in 25.4.
				hasEdgeExpress=true;
			}
			if(isEnabled(ProgramName.Xcharge,ProgramProperties.PropertyDescs.XCharge.XChargePreventSavingNewCC)) {
				dictionaryEnabledProcessors["X-Charge"]=idx++;
				hasXCharge=true;
			}
			if(isEnabled(ProgramName.PayConnect,PayConnect.ProgramProperties.PayConnectPreventSavingNewCC)) {
				dictionaryEnabledProcessors["PayConnect"]=idx++;
				hasPayConnect=true;
			}
			if(isEnabled(ProgramName.PaySimple,PaySimple.PropertyDescs.PaySimplePreventSavingNewCC)) {
				dictionaryEnabledProcessors["PaySimple"]=idx++;
				hasPaySimple=true;
			}
			if(dictionaryEnabledProcessors.Count>1) {
				List<string> listCreditCardProcessors=dictionaryEnabledProcessors.Select(x => x.Key).ToList();
				InputBoxParam inputBoxParam=new InputBoxParam();
				if(listCreditCardProcessors.Count>=10){
					inputBoxParam.InputBoxType_=InputBoxType.ComboMultiSelect;
				}
				else{
					inputBoxParam.InputBoxType_=InputBoxType.ListBoxMulti;
				}
				inputBoxParam.LabelText=Lan.g(this,"For which credit card processing company would you like to add this card?"); 
				inputBoxParam.ListSelections=listCreditCardProcessors;
				InputBox inputBox=new InputBox(inputBoxParam);
				inputBox.ShowDialog();
				if(inputBox.IsDialogCancel) {
					return;
				}
				hasEdgeExpress=dictionaryEnabledProcessors.ContainsKey("Global Payments V1") && inputBox.SelectedIndices.Contains(dictionaryEnabledProcessors["Global Payments V1"]);
				hasXCharge=dictionaryEnabledProcessors.ContainsKey("X-Charge") && inputBox.SelectedIndices.Contains(dictionaryEnabledProcessors["X-Charge"]);
				hasPayConnect=dictionaryEnabledProcessors.ContainsKey("PayConnect") && inputBox.SelectedIndices.Contains(dictionaryEnabledProcessors["PayConnect"]);
				hasPaySimple=dictionaryEnabledProcessors.ContainsKey("PaySimple") && inputBox.SelectedIndices.Contains(dictionaryEnabledProcessors["PaySimple"]);
			}
			else if(dictionaryEnabledProcessors.Count==0){//not storing CC numbers and both PayConnect and X-Charge are disabled
				MsgBox.Show(this,"Not allowed to store credit cards.");
				return;
			}
			CreditCard creditCard=null;
			HashSet<long> hashSetNumsBefore=_listCreditCards.Select(x => x.CreditCardNum).ToHashSet();
			using IDisposable saves=_apiList?.Saves();
			if(hasEdgeExpress) {
				//The X-Web ID, Terminal ID, Auth Key (stored encrypted) and payment type, set and well formed for the current clinic.
				if(!PaymentWindowRules.ShowEdgeExpress(Clinics.ClinicNum)) {
					MsgBox.Show(this,"Global Payments V1 is not set up properly for the current clinic. Fix this and try again.");
					return;
				}
				bool doUseRCM=MsgBox.Show("EdgeExpress",MsgBoxButtons.YesNo,"Would you like to add this card via the terminal?\r\n"
					+"No will require the card information be typed manually.");
				CardRun cardRun=null;
				if(!StartSaveCard(doUseRCM ? CreditCardSource.EdgeExpressRCM : CreditCardSource.EdgeExpressCNP,ref cardRun)) {
					return;
				}
				Cursor=Cursors.WaitCursor;
				try {
					if(doUseRCM) {
						using IDisposable login=CardLogins.Use(cardRun);
						EdgeExpress.RcmResponse rcmResponse=EdgeExpress.RCM.CreateAlias(_patient,Clinics.ClinicNum,isWebPayment:false);
						Cursor=Cursors.Default;
						if(rcmResponse.ALIAS.IsNullOrEmpty()) {
							throw new ODException("Alias from EdgeExpress is empty.");
						}
						creditCard=CreditCards.CreateNewOpenEdgeCard(_patient.PatNum,Clinics.ClinicNum,rcmResponse.ALIAS,rcmResponse.EXPMONTH,rcmResponse.EXPYEAR,
							rcmResponse.ACCOUNT,CreditCardSource.EdgeExpressRCM);
						EndSaveCard(ref cardRun,CardOutcome.Approved,creditCard);
					}
					else if(TrySaveCardByServer(ref cardRun) || CardLogins.AreLeftOut()) {
						//saved there, or staff were told why not; the start refused what the server doesn't send
					}
					//Card Not Present API
					else {
						//The session and the query after it use the current clinic's credentials and return settings.
						long clinicNumSession=EdgeExpress.CNP.ResolveClinicNum(_patient.PatNum,doUseCurrentClinicNum:true);
						Cursor=Cursors.Default;
						//Shows the card processor's page (WebView2), then processes the result without creating a new payment.
						XWebResponse xWebResponseProcessed=EdgeExpressL.RunPayPage(this,clinicNumSession,
							returnUrl => EdgeExpress.CNP.GetUrlForCreditCardAlias(_patient.PatNum,CreditCardSource.EdgeExpressCNP,isWebPayment:false,
								doUseCurrentClinicNum:true,clinicNum:clinicNumSession,returnUrl:returnUrl),
							paymentExisting:null,doCreatePayment:false);
						if(LedgerCalls.IsOn() && xWebResponseProcessed.TransactionStatus.In(XWebTransactionStatus.EdgeExpressCompleteAliasCreated,XWebTransactionStatus.EdgeExpressCompletePaymentApproved)
							&& !string.IsNullOrEmpty(xWebResponseProcessed.Alias))
						{
							CreditCard creditCardNew=CreditCards.MakeFromXWeb(xWebResponseProcessed);
							EndSaveCard(ref cardRun,creditCardNew==null ? CardOutcome.NotSent : CardOutcome.Approved,creditCardNew,xWebResponseProcessed.XWebResponseNum);
						}
						string userMessage=EdgeExpress.CNP.GetUserMessage(xWebResponseProcessed);
						if(userMessage!="") {
							MessageBox.Show(this,userMessage);
						}
						//A pending result is not known yet: reconciliation keeps checking, and the message above said so.
						if(xWebResponseProcessed.TransactionStatus!=XWebTransactionStatus.EdgeExpressPending
							&& !xWebResponseProcessed.TransactionStatus.In(
								XWebTransactionStatus.EdgeExpressCompleteAliasCreated,
								XWebTransactionStatus.EdgeExpressCompletePaymentApproved))
						{
							throw new ODException(xWebResponseProcessed.DebugError);
						}
					}
				}
				catch(Exception ex) {
					Cursor=Cursors.Default;
					FriendlyException.Show(Lans.g(this,"There was a problem adding the credit card.  Please try again."),ex);
				}
				EndSaveCard(ref cardRun,CardOutcome.Declined);
			}
			if(hasXCharge) {
				Program program=Programs.GetCur(ProgramName.Xcharge);
				string path=Programs.GetProgramPath(program);
				string xUsername=ProgramProperties.GetPropVal(program.ProgramNum,"Username",Clinics.ClinicNum).Trim();
				string xPassword=CardLogins.GetXChargePassword(program.ProgramNum,Clinics.ClinicNum).Trim();
				//Force user to retry entering information until it's correct or they press cancel
				while(!File.Exists(path) || string.IsNullOrEmpty(xPassword) || string.IsNullOrEmpty(xUsername)) {
					MsgBox.Show(this,"The Path, Username, and/or Password for X-Charge have not been set or are invalid.");
					if(!Security.IsAuthorized(EnumPermType.Setup)) {
						return;
					}
					using FormXchargeSetup formXchargeSetup=new FormXchargeSetup();//refreshes program and program property caches on OK click
					formXchargeSetup.ShowDialog();
					if(formXchargeSetup.DialogResult!=DialogResult.OK) {//if user presses cancel, return
						return;
					}
					program=Programs.GetCur(ProgramName.Xcharge);//refresh local variable prog to reflect any changes made in setup window
					path=Programs.GetProgramPath(program);
					xUsername=ProgramProperties.GetPropVal(program.ProgramNum,"Username",Clinics.ClinicNum).Trim();
					xPassword=CardLogins.GetXChargePassword(program.ProgramNum,Clinics.ClinicNum).Trim();
				}
				ProcessStartInfo processStartInfo=new ProcessStartInfo(path);
				processStartInfo.UseShellExecute=true;//Through the shell, the .NET Framework default (the .NET default is false).
				string resultFile=PrefC.GetRandomTempFile("txt");
				try {
						File.Delete(resultFile);//delete the old result file.					
				}
				catch {
					MsgBox.Show(this,"Could not delete XResult.txt file.  It may be in use by another program, flagged as read-only, or you might not have sufficient permissions.");
					return;
				}
				processStartInfo.Arguments="";
				processStartInfo.Arguments+="/TRANSACTIONTYPE:ArchiveVaultAdd /LOCKTRANTYPE ";
				processStartInfo.Arguments+="/RESULTFILE:\""+resultFile+"\" ";
				processStartInfo.Arguments+="/USERID:"+xUsername+" ";
				processStartInfo.Arguments+="/PASSWORD:"+xPassword+" ";
				processStartInfo.Arguments+="/VALIDATEARCHIVEVAULTACCOUNT ";
				processStartInfo.Arguments+="/STAYONTOP ";
				processStartInfo.Arguments+="/SMARTAUTOPROCESS ";
				processStartInfo.Arguments+="/AUTOCLOSE ";
				processStartInfo.Arguments+="/HIDEMAINWINDOW ";
				processStartInfo.Arguments+="/SMALLWINDOW ";
				processStartInfo.Arguments+="/NORESULTDIALOG ";
				processStartInfo.Arguments+="/TOOLBAREXITBUTTON ";
				CardRun cardRun=null;
				if(!StartSaveCard(CreditCardSource.XServer,ref cardRun)) {
					return;
				}
				processStartInfo.Arguments=CardLogins.Fill(processStartInfo.Arguments,cardRun);
				Cursor=Cursors.WaitCursor;
				Process process=new Process();
				process.StartInfo=processStartInfo;
				process.EnableRaisingEvents=true;
				process.Start();
				process.WaitForExit();
				Thread.Sleep(200);//Wait 2/10 second to give time for file to be created.
				Cursor=Cursors.Default;
				string resultMsg="";
				string line="";
				string xChargeToken="";
				string accountMasked="";
				string exp="";;
				bool insertCard=false;
				using TextReader textReader=new StreamReader(resultFile);
				try {
					line=textReader.ReadLine();
					while(line!=null) {
						if(resultMsg!="") {
							resultMsg+="\r\n";
						}
						resultMsg+=line;
						if(line.StartsWith("RESULT=")) {
							if(line!="RESULT=SUCCESS") {
								throw new Exception("X-Charge result was not success.");
							}
							insertCard=true;
						}
						if(line.StartsWith("XCACCOUNTID=")) {
							xChargeToken=PIn.String(line.Substring(12));
						}
						if(line.StartsWith("ACCOUNT=")) {
							accountMasked=CardNumberMask.Mask(PIn.String(line.Substring(8)));
						}
						if(line.StartsWith("EXPIRATION=")) {
							exp=PIn.String(line.Substring(11));
						}
						line=textReader.ReadLine();
					}
					if(insertCard && xChargeToken!="") {//Might not be necessary but we've had successful charges with no tokens returned before.
						creditCard=CreditCards.CreateNewOpenEdgeCard(_patient.PatNum,Clinics.ClinicNum,xChargeToken,exp.Substring(0,2),exp.Substring(2,2),
							accountMasked,CreditCardSource.XServer);//writes the Audit Trail
						EndSaveCard(ref cardRun,CardOutcome.Approved,creditCard);
					}
				}
				catch(Exception ex) {
					string errMsg=Lans.g(this,"There was a problem adding the credit card.  Please try again.");
					if(ex.Message=="X-Charge result was not success.") {
						MessageBox.Show(errMsg);
					}
					else {
						FriendlyException.Show(errMsg,ex);
					}
				}
				EndSaveCard(ref cardRun,CardOutcome.Declined);
			}
			if(hasPayConnect) {
				Program program=Programs.GetCur(ProgramName.PayConnect);
				string payconnectVersion=ProgramProperties.GetPropVal(program.ProgramNum,PayConnect.ProgramProperties.ProgramVersion,Clinics.ClinicNum);
				//IsConfigured is false for a clinic still set to PayConnect 1.0, which was removed; saving PayConnect Setup moves it to version 2.
				if(!PayConnect2.IsConfigured(Clinics.ClinicNum)) {
					MsgBox.Show(this,"PayConnect is not set up for the current clinic. Enter the API key and the clinic's Secret in Setup, Program Links, "
						+"PayConnect, and try again.");
				}
				else if(payconnectVersion==PayConnect.Version2) {
					CardRun cardRun=null;
					if(!StartSaveCard(CreditCardSource.PayConnect,ref cardRun)) {
						return;
					}
					using FormPayConnect2iFrame formPayConnect2IFrame=new FormPayConnect2iFrame(Clinics.ClinicNum,isAddingCard:true);
					using CardWait cardWait=cardRun!=null && cardRun.IsByServer ? new CardWait(cardRun,TimeProvider.System) : null;
					if(cardWait!=null) {
						if(!CardPageL.TryStart(cardWait,"",out CardServerEnd cardServerEnd)) {
							CardRunL.Finish(this,cardRun,cardServerEnd);
							return;
						}
						formPayConnect2IFrame.UrlOfServer=cardWait.Page?.Url??"";
						if(formPayConnect2IFrame.UrlOfServer=="") {
							CardWaitL.Leave(cardWait,CardLeave.NotShown,isVoid:false);
							MsgBox.Show(this,"PayConnect's form could not be opened. The card was not saved.");
							return;
						}
						_=cardWait.Watch(null,() => { });//the server hears that a window waits
					}
					formPayConnect2IFrame.ShowDialog();
					if(cardWait!=null && string.IsNullOrEmpty(formPayConnect2IFrame.GetResponse()?.iFrameResponse?.Response?.CardToken)) {//only the page tells the token
						CardWaitL.Leave(cardWait,CardLeave.Closed,isVoid:false);
					}
					PayConnect2.PayConnect2Response response=formPayConnect2IFrame.GetResponse();
					if(response==null) {
						EndSaveCard(ref cardRun,CardOutcome.NotSent);
						return;
					}
					else if(response.ResponseType==PayConnect2.ResponseType.IFrame && !response.iFrameResponse.Response.CardToken.IsNullOrEmpty()) {
						PayConnect2.iFrameListenerResponse cardData=response.iFrameResponse.Response;
						//Only a token is ever stored. FormPayConnect2iFrame already refuses a card number inside track data; raw track data that still got
						//here is refused too, never stored.
						if(PayConnect2.IsTrackTwoData(cardData.CardToken)) {
							EndSaveCard(ref cardRun,CardOutcome.Declined);
							MsgBox.Show(this,"The card reader returned card data instead of a token, so the card was not saved. Key the card in instead.");
							FillGrid();
							return;
						}
						if(!int.TryParse(cardData.ExpiryYear,out int expiryYearParsed) || !int.TryParse(cardData.ExpiryMonth,out int expiryMonthParsed)
							|| expiryMonthParsed<1 || expiryMonthParsed>12 || expiryYearParsed<1)
						{
							EndSaveCard(ref cardRun,CardOutcome.Declined);
							MsgBox.Show(this,"PayConnect did not return a valid expiration date, so the card was not saved. Try again.");
							FillGrid();
							return;
						}
						CreditCard newCreditCard=new CreditCard();
						newCreditCard.IsNew=true;
						newCreditCard.PatNum=_patient.PatNum;
						newCreditCard.ItemOrder=CreditCards.GetItemOrderOfNew(_patient.PatNum);
						int expiryYear=expiryYearParsed;
						int expiryMonth=expiryMonthParsed;
						newCreditCard.CCExpiration=new DateTime(expiryYear,expiryMonth,DateTime.DaysInMonth(expiryYear,expiryMonth));
						//PayConnect informed us that the last 4 digits of the token are the same as the last 4 digits
						//of the credit card that was used to create the token. Get the last 4 characters
						//of the token string and then pad left with 'X' to make it look like a masked CC number.
						newCreditCard.CCNumberMasked=cardData.CardToken.Substring(cardData.CardToken.Length-4).PadLeft(16,'X');
						newCreditCard.Zip=cardData.ZipCode;
						newCreditCard.PayConnectToken="";
						newCreditCard.PayConnectTokenExp=new DateTime(expiryYear,expiryMonth,DateTime.DaysInMonth(expiryYear,expiryMonth));//Testing has shown that this is now the same as the CC expiry.
						newCreditCard.PayConnectToken=cardData.CardToken;
						newCreditCard.CCSource=CreditCardSource.PayConnect;
						PayConnect2.SetCardHolderNameFromVendor(newCreditCard,cardData.CardHolder,wasCardEntered:true);//25.1: keep the name on the card.
						newCreditCard.ClinicNum=Clinics.ClinicNum;
						newCreditCard.Procedures=PrefC.GetString(PrefName.DefaultCCProcs);
						if(LedgerCalls.IsOn()) {//MA-ROUTE-LEDGER
							EndSaveCard(ref cardRun,CardOutcome.Approved,newCreditCard);
						}
						else {
							CreditCards.Insert(newCreditCard);
							SecurityLogs.MakeLogEntry(EnumPermType.CreditCardEdit,_patient.PatNum,"Credit Card Added");
						}
					}
					EndSaveCard(ref cardRun,CardOutcome.NotSent);//the page was closed without a card
				}
			}
			if(hasPaySimple && !PaySimple.HasCredentials(Clinics.ClinicNum)) {
				MsgBox.Show(this,"PaySimple is not set up for the current clinic. Enter the API user name and key in Setup, Program Links, PaySimple, "
					+"and try again.");
			}
			else if(hasPaySimple) {
				using FormPaySimple formPaySimple=new FormPaySimple(Clinics.ClinicNum,_patient,(decimal)0.01,creditCard,isAddingCard:true);
				CardRun cardRun=null;
				if(LedgerCalls.IsOn()) {//MA-ROUTE-LEDGER
					formPaySimple.FuncStartCard=(kind,amount,isAch) => StartSaveCard(isAch ? CreditCardSource.PaySimpleACH : CreditCardSource.PaySimple,ref cardRun);
					formPaySimple.FuncUseLogin=() => CardLogins.Use(cardRun);
				}
				formPaySimple.ShowDialog();
				EndSaveCard(ref cardRun,formPaySimple.CreditCardToSave!=null ? CardOutcome.Approved : formPaySimple.WasPaymentAttempted ? CardOutcome.Declined : CardOutcome.NotSent,
					formPaySimple.CreditCardToSave);
			}
			FillGrid();
			if(_apiList!=null) {
				_hashSetNumsBefore=hashSetNumsBefore;
				return;
			}
			SelectAdded(hashSetNumsBefore);
			return;
		}

		///<summary>The card that was not in the list before: it is the first row, not the last.</summary>
		private void SelectAdded(HashSet<long> hashSetNumsBefore) {
			int index=_listCreditCards.FindIndex(x => !hashSetNumsBefore.Contains(x.CreditCardNum));
			if(index>=0) {
				gridMain.SetAll(false);
				gridMain.SetSelected(index,true);
			}
		}

		#region MA-ROUTE-LEDGER
		///<summary>Before a card company is asked to store a card: false when it must not be, which was told. Always true with the area off.</summary>
		private bool StartSaveCard(CreditCardSource creditCardSource,ref CardRun cardRun) {
			if(!LedgerCalls.IsOn()) {
				return true;
			}
			cardRun=CardRunL.Start(this,new CardStart(CardKinds.SaveCard,creditCardSource,Clinics.ClinicNum,null) { PatNum=_patient.PatNum,
				CanWait=creditCardSource==CreditCardSource.EdgeExpressCNP || creditCardSource==CreditCardSource.PayConnect });
			return cardRun!=null;
		}

		///<summary>Global Payments V1's page for a card that the server saves. False: this window has to show it and to save the card.</summary>
		private bool TrySaveCardByServer(ref CardRun cardRun) {
			if(cardRun==null || !cardRun.IsByServer) {
				return false;
			}
			CardRun cardRunByServer=cardRun;
			cardRun=null;
			Cursor=Cursors.Default;
			if(CardPageL.Run(this,cardRunByServer,Clinics.ClinicNum).Result==CardServerResult.Approved) {
				CardRunL.Record(this,cardRunByServer,new CardOutcome(CardOutcome.Approved));
			}
			return true;
		}

		///<summary>What came of it, once; the API saves the card and writes the log.</summary>
		private void EndSaveCard(ref CardRun cardRun,string result,CreditCard creditCard=null,long xWebResponseNum=0) {
			if(cardRun==null) {
				return;
			}
			CardRun cardRunEnded=cardRun;
			cardRun=null;
			CardRunL.Record(this,cardRunEnded,new CardOutcome(result) { CardToSave=creditCard,XWebResponseNum=xWebResponseNum });
		}

		private void SwapRouted(int index,int indexOther) {
			if(_apiList!=null && _apiList.SayIfLoading()) {
				return;
			}
			List<CreditCard> listCreditCards=new List<CreditCard>(_listCreditCards);
			(listCreditCards[index],listCreditCards[indexOther])=(listCreditCards[indexOther],listCreditCards[index]);
			//The cards of the web pages of a practice's portal are not in this window; they keep their places after these.
			listCreditCards.AddRange((_apiList==null ? CreditCards.RefreshAll(_patient.PatNum) : _apiList.Shown.ListAll).FindAll(x => !_listCreditCards.Exists(y => y.CreditCardNum==x.CreditCardNum)));
			using IDisposable saves=_apiList?.Saves();//its answer brings the list, with the same card chosen
			if(!LedgerL.TrySave(this,() => CreditCardSaves.SetOrder(this,_patient.PatNum,listCreditCards)) || _apiList!=null) {
				return;
			}
			FillGrid();
			gridMain.SetSelected(indexOther,true);
		}
		#endregion MA-ROUTE-LEDGER

		private void butMoveTo_Click(object sender,EventArgs e) {
			if(gridMain.GetSelectedIndex()<0) {
				MsgBox.Show(this,"Please select a card first.");
				return;
			}
			CreditCard creditCard=_listCreditCards[gridMain.GetSelectedIndex()];//the one that is asked about: the list can change while the windows below are open
			// block users from moving cards with recurring charges
			if(CreditCards.IsRecurring(creditCard)) {
				MsgBox.Show(Lan.g(this, "Cannot move a credit card with active recurring charges. Please clear recurring charges before moving the card to another patient."));
				return;
			}
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Move this credit card information to a different patient account?")) {
				return;
			}
			FrmPatientSelect frmPatientSelect=new FrmPatientSelect();
			frmPatientSelect.ShowDialog();
			if(frmPatientSelect.IsDialogCancel) {
				return;
			}
			long patNum=creditCard.PatNum;
			if(LedgerCalls.IsOn()) {//MA-ROUTE-LEDGER: with both log lines
				using IDisposable saves=_apiList?.Saves();
				if(LedgerL.TrySave(this,() => CreditCardSaves.Move(creditCard,frmPatientSelect.PatNumSelected))) {
					FillGrid();
					MsgBox.Show(this,"Credit card moved successfully");
				}
				return;
			}
			creditCard.PatNum=frmPatientSelect.PatNumSelected;
			creditCard.ItemOrder=CreditCards.GetMaxItemOrderForPat(frmPatientSelect.PatNumSelected)+1;
			CreditCards.Update(creditCard);
			FillGrid();
			MsgBox.Show(this,"Credit card moved successfully");
			SecurityLogs.MakeLogEntry(EnumPermType.CreditCardMove,patNum,$"Credit card {creditCard.CreditCardNum} moved to {RecordReferenceText.Of(RecordKind.Patient,frmPatientSelect.PatNumSelected)}",
				creditCard.CreditCardNum,DateTime.MinValue);
			SecurityLogs.MakeLogEntry(EnumPermType.CreditCardMove,frmPatientSelect.PatNumSelected,$"Credit card {creditCard.CreditCardNum} moved from {RecordReferenceText.Of(RecordKind.Patient,patNum)}",
				creditCard.CreditCardNum,DateTime.MinValue);
		}

		private void butUp_Click(object sender,EventArgs e) {
			int selectedIndex=gridMain.GetSelectedIndex();
			if(selectedIndex==-1) {
				MsgBox.Show(this,"Please select a card first.");
				return;
			}
			if(selectedIndex==0) {
				return;//can't move up any more
			}
			if(LedgerCalls.IsOn()) {
				SwapRouted(selectedIndex,selectedIndex-1);
				return;
			}
			int idxOld;
			int idxNew;
			CreditCard creditCardOld;
			CreditCard creditCardNew;
			idxOld=_listCreditCards[selectedIndex].ItemOrder;
			idxNew=idxOld+1; 
			for(int i=0;i<_listCreditCards.Count;i++) {
				if(_listCreditCards[i].ItemOrder==idxOld) {
					creditCardOld=_listCreditCards[i];
					creditCardNew=_listCreditCards[i-1];
					creditCardOld.ItemOrder=creditCardNew.ItemOrder;
					creditCardNew.ItemOrder-=1;
					CreditCards.Update(creditCardOld);
					CreditCards.Update(creditCardNew);
				}
			}
			FillGrid();
			gridMain.SetSelected(selectedIndex-1,true);
		}

		private void butDown_Click(object sender,EventArgs e) {
			int selectedIndex=gridMain.GetSelectedIndex();
			if(selectedIndex==-1) {
				MsgBox.Show(this,"Please select a card first.");
				return;
			}
			if(selectedIndex==_listCreditCards.Count-1) {
				return;//can't move down any more
			}
			if(LedgerCalls.IsOn()) {
				SwapRouted(selectedIndex,selectedIndex+1);
				return;
			}
			int idxOld;
			int idxNew;
			CreditCard creditCardOld;
			CreditCard creditCardNew;
			idxOld=_listCreditCards[selectedIndex].ItemOrder;
			idxNew=idxOld-1;
			for(int i=0;i<_listCreditCards.Count;i++) {
				if(_listCreditCards[i].ItemOrder==idxNew) {
					creditCardNew=_listCreditCards[i];
					creditCardOld=_listCreditCards[i-1];
					creditCardNew.ItemOrder=creditCardOld.ItemOrder;
					creditCardOld.ItemOrder-=1;
					CreditCards.Update(creditCardOld);
					CreditCards.Update(creditCardNew);
				}
			}
			FillGrid();
			gridMain.SetSelected(selectedIndex+1,true);
		}

	}
}