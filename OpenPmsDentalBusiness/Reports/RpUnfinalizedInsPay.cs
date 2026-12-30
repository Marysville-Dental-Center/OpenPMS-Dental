using CodeBase;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Linq;
using System.Reflection;
using System.Text;
using OpenPmsDentalBusiness.Api.ReportsArea;

namespace OpenPmsDentalBusiness {
	public class RpUnfinalizedInsPay {
		///<summary>Gets a list of unfinalized insurance payments.</summary>
		public static List<UnfinalizedInsPay> GetUnfinalizedInsPay(string carrierName) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<UnfinalizedInsPay>>(MethodBase.GetCurrentMethod(),carrierName);
			}
			string command=@"
				SELECT partialpay.PayType,partialpay.PatNum,partialpay.ClaimPaymentNum,partialpay.ClinicNum,partialpay.CarrierName,partialpay.Date,
				partialpay.DOS,partialpay.Amount,partialpay.ClaimNum,partialpay.CountPats
				FROM (	
						SELECT 'PartialPayment' PayType,COALESCE(MAX(claimproc.PatNum),0) PatNum,MAX(claimpayment.ClaimPaymentNum) ClaimPaymentNum,
						COUNT(DISTINCT claimproc.PatNum) CountPats,MAX(claimpayment.ClinicNum) ClinicNum,MAX(claimpayment.CarrierName) CarrierName,
						MAX(claimpayment.CheckDate) Date,COALESCE(MAX(claimproc.ProcDate),'0001-01-01') DOS,MAX(claimpayment.CheckAmt) Amount,0 ClaimNum
						FROM claimpayment 
						LEFT JOIN claimproc ON claimproc.ClaimPaymentNum=claimpayment.ClaimPaymentNum
						WHERE claimpayment.IsPartial = 1 
						AND claimpayment.CarrierName LIKE '%"+POut.String(carrierName.Trim())+"%' "+@"
						GROUP BY claimpayment.ClaimPaymentNum	
						UNION ALL	
						SELECT 'UnfinalizedPayment' PayType,MAX(claimproc.PatNum) PatNum,0 ClaimPaymentNum,1 CountPats,MAX(claimproc.ClinicNum) ClinicNum,
						MAX(carrier.CarrierName) CarrierName,MAX(claimproc.DateCP) Date,MAX(claimproc.ProcDate) DOS,SUM(claimproc.InsPayAmt) Amount,
						claimproc.ClaimNum
						FROM claimproc
						LEFT JOIN insplan ON insplan.PlanNum=claimproc.PlanNum
						LEFT JOIN carrier ON carrier.CarrierNum=insplan.CarrierNum "
						//LEFT JOIN: a payment whose plan is gone stays, with its money and without the carrier's name.
						//Filter logic here mimics batch payments in ClaimProcs.AttachAllOutstandingToPayment().
						+@"WHERE claimproc.ClaimPaymentNum = 0 AND claimproc.InsPayAmt != 0 
							AND claimproc.Status IN("+POut.Int((int)ClaimProcStatus.Received)+","
							+POut.Int((int)ClaimProcStatus.Supplemental)+","+POut.Int((int)ClaimProcStatus.CapClaim)+@") 
							AND claimproc.IsTransfer=0 "
							+(carrierName.Trim()=="" ? "" : "AND carrier.CarrierName LIKE '%"+POut.String(carrierName.Trim())+"%' ")+@"
						GROUP BY claimproc.ClaimNum	
			) partialpay";
			DataTable table=ReportsComplex.RunFuncOnReportServer(()=> Db.GetTable(command));
			List<Patient> listPats=Patients.GetMultPats(table.Select().Select(x => PIn.Long(x["PatNum"].ToString())).ToList()).ToList();
			List<Claim> listClaims=Claims.GetClaimsFromClaimNums(table.Select().Select(x => PIn.Long(x["ClaimNum"].ToString())).ToList());
			List<ClaimPayment> listPayments=ClaimPayments.GetByClaimPaymentNums(table.Select().Select(x => PIn.Long(x["ClaimPaymentNum"].ToString()))
				.ToList());
			List<UnfinalizedInsPay> listUnfinalizedInsPay=new List<UnfinalizedInsPay>();
			for(int i=0;i<table.Rows.Count;i++) {
				listUnfinalizedInsPay.Add(new UnfinalizedInsPay(table.Rows[i]["PayType"].ToString(),
					//One who is gone keeps the number: number 0 would lead to whoever is selected in the program.
					listPats.FirstOrDefault(x => x.PatNum==PIn.Long(table.Rows[i]["PatNum"].ToString()))
						??new Patient { PatNum=PIn.Long(table.Rows[i]["PatNum"].ToString()),LName="",FName="",MiddleI="" },
					PIn.Long(table.Rows[i]["ClinicNum"].ToString()),
					table.Rows[i]["CarrierName"].ToString(),
					PIn.Date(table.Rows[i]["Date"].ToString()),
					PIn.Date(table.Rows[i]["DOS"].ToString()),
					PIn.Double(table.Rows[i]["Amount"].ToString()),
					listPayments.FirstOrDefault(x => x.ClaimPaymentNum==PIn.Long(table.Rows[i]["ClaimPaymentNum"].ToString())),
					listClaims.FirstOrDefault(x => x.ClaimNum==PIn.Long(table.Rows[i]["ClaimNum"].ToString())),
					PIn.Int(table.Rows[i]["CountPats"].ToString())
				));
			}
			return listUnfinalizedInsPay;
		}

		///<summary>Class that contains a singular unfinalized insurance payment and all relevant information. Could be a partial payment or 
		///a paid claim with no check attached.</summary>
		public class UnfinalizedInsPay {
			public UnfinalizedPaymentType Type;
			public Patient PatientCur;
			public Clinic ClinicCur;
			public Carrier CarrierCur;
			public ClaimPayment ClaimPaymentCur;
			public Claim ClaimCur;
			public DateTime Date;
			public DateTime DateOfService;
			public double Amount;
			public int CountPats;
			///<summary>As the list shows it: last name, first name, middle initial.</summary>
			public string PatientName;
			///<summary>True for a row of the OpenPMS API's answer, until ReadRecords: the patient, the claim and the payment have only their numbers.</summary>
			private bool _hasNumbersOnly;

			public UnfinalizedInsPay() {
				//Need for serialization
			}

			public UnfinalizedInsPay(string type,Patient patCur,long clinicNumCur,string carrierCur,DateTime date,DateTime dateOfService,double amt,
				ClaimPayment claimPay,Claim claim,int countPats) 
			{
				//assign passed-in values
				Type=(UnfinalizedPaymentType)Enum.Parse(typeof(UnfinalizedPaymentType),type);
				if(patCur == null) {
					PatientCur=new Patient {
						FName="",
						LName="",
						MiddleI=""
					};
				}
				else {
					PatientCur=patCur;
				}
				ClinicCur=Clinics.GetClinic(clinicNumCur)??
					new Clinic {//creating new clinic with Unassigned as description. The clinic will not get inserted into the db.
					ClinicNum=0,
					Description="Unassigned",
					Abbr="Unassigned"
				};
				//find CarrierCur. GetCarrier uses the H List if possible.
				CarrierCur=Carriers.GetCarrierByName(carrierCur)??new Carrier() { CarrierName=carrierCur };
				ClaimPaymentCur=claimPay;
				ClaimCur=claim;
				Date=date;
				DateOfService=dateOfService;
				Amount=amt;
				CountPats=countPats;
				PatientName=PatientCur.GetNameLFnoPref();
			}

			///<summary>RD-8: a row of the table Payments of the report UnfinalizedInsPay. Throws ApiException for one without a column.</summary>
			public UnfinalizedInsPay(ReportAnswerRow reportAnswerRow)
				:this(GetPaymentType(reportAnswerRow.GetText("Type")).ToString(),null,PrefC.HasClinicsEnabled ? reportAnswerRow.GetNum("ClinicNum") : 0,reportAnswerRow.GetText("Carrier"),
					reportAnswerRow.GetDate("Date"),reportAnswerRow.GetDate("DateService"),(double)reportAnswerRow.GetMoney("Amount"),null,null,(int)reportAnswerRow.GetNum("PatCount"))
			{
				_hasNumbersOnly=true;
				PatientCur.PatNum=reportAnswerRow.GetNum("PatNum");
				if(!reportAnswerRow.IsNull("Patient")) {
					PatientName=reportAnswerRow.GetText("Patient");
				}
				if(!reportAnswerRow.IsNull("ClaimNum")) {
					ClaimCur=new Claim { ClaimNum=reportAnswerRow.GetNum("ClaimNum") };
				}
				if(!reportAnswerRow.IsNull("ClaimPaymentNum")) {
					ClaimPaymentCur=new ClaimPayment { ClaimPaymentNum=reportAnswerRow.GetNum("ClaimPaymentNum") };
				}
			}

			private static UnfinalizedPaymentType GetPaymentType(string type) {
				switch(type) {
					case "PartialPayment":
						return UnfinalizedPaymentType.PartialPayment;
					case "UnfinalizedPayment":
						return UnfinalizedPaymentType.UnfinalizedPayment;
					default:
						throw ReportAnswer.MakeInvalid("a payment of a type that is not known");
				}
			}

			///<summary>Before something is done with the row: the patient, the claim and the payment as they are now, when only their numbers were read. A claim or a payment that is gone is null.</summary>
			public void ReadRecords() {
				if(!_hasNumbersOnly) {
					return;
				}
				Patient patient=Patients.GetPat(PatientCur.PatNum)??PatientCur;
				Claim claim=ClaimCur==null ? null : Claims.GetClaim(ClaimCur.ClaimNum);
				ClaimPayment claimPayment=ClaimPaymentCur==null ? null : ClaimPayments.GetOne(ClaimPaymentCur.ClaimPaymentNum);
				PatientCur=patient;//all three or, when one has no answer, none
				ClaimCur=claim;
				ClaimPaymentCur=claimPayment;
				_hasNumbersOnly=false;
			}

			public enum UnfinalizedPaymentType {
				[Description("Partial Payment")]
				PartialPayment,
				[Description("Unfinalized Payment")]
				UnfinalizedPayment
			}
		}
	}
}
