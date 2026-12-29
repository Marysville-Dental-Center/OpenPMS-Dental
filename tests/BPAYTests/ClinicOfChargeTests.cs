// The account at the card company that a card transaction is sent with: the one of the clinic that charged the card, not of the patient's clinic (docs/port-notes/BUGS-LEDGER-2.md). X-Web and the web
// page of Global Payments V1 answer from a script. Synthetic data on a scratch database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Reflection;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.WebTypes.Shared.XWeb;
using UnitTestsCore;

namespace BPAYTests {
	public partial class CardChargeWindowTests {
		private const string ID_PRACTICE="800000000000";
		private const string ID_OF_PATIENTS_CLINIC="800000000001";
		private const string ID_OF_OTHER_CLINIC="800000000002";

		private void SetAccount(ProgramName programName,long clinicNum,string xWebID) {
			foreach((string desc,string value) in new[] { ("XWebID",xWebID),("AuthKey","fakeAuthKeyForTests0000000000000"),("TerminalID","80000001"),("PaymentType",_payType.ToString()),
				("IsOnlinePaymentsEnabled","1") })
			{
				string descOfProgram=desc;
				if(programName==ProgramName.EdgeExpress) {
					descOfProgram=(string)typeof(ProgramProperties.PropertyDescs.EdgeExpress).GetField(desc)!.GetValue(null)!;
				}
				DataCore.NonQ("DELETE FROM programproperty WHERE ClinicNum="+POut.Long(clinicNum)+" AND ProgramNum="+POut.Long(Programs.GetProgramNum(programName))+" AND PropertyDesc='"
					+POut.String(descOfProgram)+"'");
				DataCore.NonQ("INSERT INTO programproperty (ProgramNum,PropertyDesc,PropertyValue,ComputerName,ClinicNum,IsMasked,IsHighSecurity) VALUES ("
					+POut.Long(Programs.GetProgramNum(programName))+",'"+POut.String(descOfProgram)+"','"+POut.String(value)+"','',"+POut.Long(clinicNum)+",0,0)");
			}
		}

		///<summary>The patient's clinic and another one, each with its own account, as the practice's rows for "no clinic". The action gets the numbers of both clinics.</summary>
		private void WithTwoAccounts(ProgramName programName,Action<long,long> action) {
			PrefT.UpdateBool(PrefName.EasyNoClinics,false);
			Clinic clinicOfPatient=ClinicT.CreateClinic("Example Clinic A");
			Clinic clinicOther=ClinicT.CreateClinic("Example Clinic B");
			Clinics.RefreshCache();
			try {
				Enable(programName);
				SetAccount(programName,0,ID_PRACTICE);
				SetAccount(programName,clinicOfPatient.ClinicNum,ID_OF_PATIENTS_CLINIC);
				SetAccount(programName,clinicOther.ClinicNum,ID_OF_OTHER_CLINIC);
				Cache.Refresh(InvalidType.Programs);
				action(clinicOfPatient.ClinicNum,clinicOther.ClinicNum);
			}
			finally {
				XWebs.Mock=null;
				DataCore.NonQ("DELETE FROM programproperty WHERE ClinicNum IN("+POut.Long(clinicOfPatient.ClinicNum)+","+POut.Long(clinicOther.ClinicNum)+")");
				Cache.Refresh(InvalidType.Programs);
				PrefT.RevertPrefChanges();
			}
		}

		private (Patient patient,Payment payment) NewPaymentOfClinic(long clinicNumOfPatient,long clinicNumOfPayment) {
			(Patient patient,Payment payment)=NewPayment();
			Patient patientOld=patient.Copy();
			patient.ClinicNum=clinicNumOfPatient;
			Patients.Update(patient,patientOld);
			payment.ClinicNum=clinicNumOfPayment;
			Payments.Update(payment,false);
			return (patient,payment);
		}

		///<summary>The account that the last request was sent with.</summary>
		private static string GetAccount(string request) {
			foreach(string id in new[] { ID_PRACTICE,ID_OF_PATIENTS_CLINIC,ID_OF_OTHER_CLINIC }) {
				if(request.Contains(id)) {
					return id;
				}
			}
			return "";
		}

		///<summary>A sale on the page, a refund, a void and a capture, for a payment of another clinic than the patient's and for one without a clinic. The card company knows a transaction only by the
		///account that made it.</summary>
		[TestMethod]
		public void AWebTransaction_IsSentWithTheAccountOfThePaymentsClinic() {
			WithTwoAccounts(ProgramName.EdgeExpress,(clinicNumOfPatient,clinicNumOther) => {
				foreach((long clinicNumOfPayment,string expected) in new[] { (clinicNumOther,ID_OF_OTHER_CLINIC),(0L,ID_PRACTICE) }) {
					foreach(EdgeExpressTransType edgeExpressTransType in new[] { EdgeExpressTransType.CreditSale,EdgeExpressTransType.CreditAuth,EdgeExpressTransType.CreditReturn,
						EdgeExpressTransType.CreditVoid,EdgeExpressTransType.CreditOnlineCapture })
					{
						(Patient patient,Payment payment)=NewPaymentOfClinic(clinicNumOfPatient,clinicNumOfPayment);
						string request="";
						XWebs.Mock=new XWebs.MockXWebs { ResponseForRequest=(input,url) => {
							request=input;
							throw new WebException("no connection",WebExceptionStatus.ConnectFailure);//so that no page is opened
						} };
						LedgerWindowRig.Run(() => {
							FormPayment formPayment=Open(patient,payment);
							LedgerWindowRig.WithOpen(formPayment,() => Assert.Throws<TargetInvocationException>(
								() => LedgerWindowRig.Call(formPayment,"MakeEdgeExpressTransactionCNP",edgeExpressTransType,50d,false,"","T1000",0d)));
						});
						Assert.AreEqual(expected,GetAccount(request),edgeExpressTransType+", payment of clinic "+clinicNumOfPayment);
					}
				}
			});
		}

		///<summary>The payment was moved to another clinic since: the account that made the charge is on its row.</summary>
		[TestMethod]
		public void AWebRefundOrVoid_IsSentWithTheAccountThatMadeTheCharge() {
			WithTwoAccounts(ProgramName.EdgeExpress,(clinicNumOfPatient,clinicNumOther) => {
				(Patient patient,Payment payment)=NewPaymentOfClinic(clinicNumOfPatient,0);
				XWebResponses.Insert(new XWebResponse { PatNum=patient.PatNum,PaymentNum=payment.PayNum,TransactionID="T2000",ClinicNum=clinicNumOther,Amount=50,DateTUpdate=DateTime.Now });
				XWebResponses.Insert(new XWebResponse { PatNum=patient.PatNum,TransactionID="T2000",ClinicNum=clinicNumOfPatient,Amount=50,DateTUpdate=DateTime.Now });//a void that was refused
				string request="";
				XWebs.Mock=new XWebs.MockXWebs { ResponseForRequest=(input,url) => {
					request=input;
					return EdgeExpressXml("000","APPROVAL","50.00","T2001");
				} };
				Assert.AreEqual(clinicNumOther,EdgeExpress.CNP.VoidTransaction(patient.PatNum,payment.ClinicNum,"T2000",50,false).ClinicNum);
				Assert.AreEqual(ID_OF_OTHER_CLINIC,GetAccount(request));
				Assert.AreEqual(0,EdgeExpress.CNP.ReturnTransaction(patient.PatNum,payment.ClinicNum,"T-of-a-terminal",50,false).ClinicNum);
				Assert.AreEqual(ID_PRACTICE,GetAccount(request),"No row of ours: the payment's clinic.");
			});
		}

		///<summary>A card that was saved on the page is known only to the account it was saved with: it is charged, changed and deleted there, whatever clinic the payment or the patient has now.</summary>
		[TestMethod]
		public void ASavedCard_IsUsedWithTheAccountThatSavedIt() {
			WithTwoAccounts(ProgramName.EdgeExpress,(clinicNumOfPatient,clinicNumOther) => {
				(Patient patient,Payment payment)=NewPaymentOfClinic(clinicNumOfPatient,0);
				XWebResponses.Insert(new XWebResponse { PatNum=patient.PatNum,Alias="alias-9",ClinicNum=clinicNumOfPatient,XWebResponseCode=XWebResponseCodes.Declined,DateTUpdate=DateTime.Now });
				XWebResponses.Insert(new XWebResponse { PatNum=patient.PatNum,Alias="alias-9",ClinicNum=clinicNumOther,XWebResponseCode=XWebResponseCodes.AliasSuccess,DateTUpdate=DateTime.Now });
				CreditCard creditCard=CreateCard(patient,CreditCardSource.EdgeExpressRCM,xChargeToken:"alias-of-a-terminal");
				creditCard.ClinicNum=clinicNumOther;
				CreditCards.Update(creditCard);
				string request="";
				XWebs.Mock=new XWebs.MockXWebs { ResponseForRequest=(input,url) => {
					request=input;
					throw new WebException("no connection",WebExceptionStatus.ConnectFailure);
				} };
				foreach((string alias,string expected) in new[] { ("alias-9",ID_OF_OTHER_CLINIC),("alias-of-a-terminal",ID_OF_OTHER_CLINIC),("alias-of-nobody",ID_PRACTICE) }) {
					LedgerWindowRig.Run(() => {
						FormPayment formPayment=Open(patient,payment);
						LedgerWindowRig.WithOpen(formPayment,() => Assert.Throws<TargetInvocationException>(
							() => LedgerWindowRig.Call(formPayment,"MakeEdgeExpressTransactionCNP",EdgeExpressTransType.CreditSale,50d,false,alias,"",0d)));
					});
					Assert.AreEqual(expected,GetAccount(request),alias);
				}
				foreach((string alias,string expected) in new[] { ("alias-9",ID_OF_OTHER_CLINIC),("alias-of-a-terminal",ID_OF_OTHER_CLINIC),("alias-of-nobody",ID_OF_PATIENTS_CLINIC) }) {
					Assert.Throws<Exception>(() => EdgeExpress.CNP.DeleteAlias(patient.PatNum,alias));
					Assert.AreEqual(expected,GetAccount(request),alias);
					Assert.Throws<Exception>(() => EdgeExpress.CNP.UpdateAlias(patient.PatNum,alias,new DateTime(2031,11,1)));
					Assert.AreEqual(expected,GetAccount(request),alias);
				}
			});
		}

		[TestMethod]
		public void AnXWebVoidOrReturn_IsSentWithTheAccountThatMadeTheCharge() {
			WithTwoAccounts(ProgramName.Xcharge,(clinicNumOfPatient,clinicNumOther) => {
				(Patient patient,Payment payment)=NewPaymentOfClinic(clinicNumOfPatient,clinicNumOther);
				XWebResponse xWebResponse=new XWebResponse { PatNum=patient.PatNum,PaymentNum=payment.PayNum,TransactionID="T3000",TransactionType="CreditSaleTransaction",Amount=50,ClinicNum=clinicNumOther,
					TransactionStatus=XWebTransactionStatus.DtgPaymentApproved,XWebResponseCode=XWebResponseCodes.Approval,DateTUpdate=DateTime.Now };
				XWebResponses.Insert(xWebResponse);
				string request="";
				XWebs.Mock=new XWebs.MockXWebs { ResponseForRequest=(input,url) => {
					request=input;
					return XWebXml("T3001");
				} };
				XWebs.VoidPayment(patient.PatNum,"Void",xWebResponse.XWebResponseNum);
				Assert.AreEqual(ID_OF_OTHER_CLINIC,GetAccount(request));
				Assert.AreEqual(clinicNumOther.ToString(),DataCore.GetScalar("SELECT ClinicNum FROM payment WHERE PatNum="+POut.Long(patient.PatNum)+" AND PayAmt<0"),"The void belongs to that clinic too.");
				CreditCard creditCard=CreateCard(patient,CreditCardSource.XWeb,xChargeToken:"alias-2");
				XWebs.ReturnPayment(patient.PatNum,"Refund",50,creditCard.CreditCardNum,false,payment.PayNum);
				Assert.AreEqual(ID_OF_OTHER_CLINIC,GetAccount(request));
				Payment paymentWithoutRow=PaymentT.MakePaymentNoSplits(patient.PatNum,20,payType:_payType);//its clinic: none
				XWebs.ReturnPayment(patient.PatNum,"Refund",20,creditCard.CreditCardNum,false,paymentWithoutRow.PayNum);
				Assert.AreEqual(ID_PRACTICE,GetAccount(request),"No row of ours: the payment's clinic.");
			});
		}
	}
}
