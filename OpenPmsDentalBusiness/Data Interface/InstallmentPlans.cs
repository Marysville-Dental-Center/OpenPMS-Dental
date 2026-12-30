using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Reflection;
using System.Text;
using CodeBase;
using DataConnectionBase;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class InstallmentPlans{
		///<summary>ANS-LEDGER (owner, 2026-12-23: "Open, but logged"): the Audit Trail line of an installment plan made, changed (planOld) or deleted. The amounts and dates, never the note.</summary>
		public static void MakeLogEntry(InstallmentPlan installmentPlan,InstallmentPlan planOld=null,bool isDeleted=false) {
			Meth.NoCheckMiddleTierRole();
			string text;
			if(isDeleted || planOld==null) {
				text="Installment plan "+installmentPlan.InstallmentPlanNum.ToString()+(isDeleted ? " deleted: " : " added: ")+installmentPlan.MonthlyPayment.ToStringNetFx("c")+" a month from "
					+installmentPlan.DateFirstPayment.ToShortDateString()+", agreed "+installmentPlan.DateAgreement.ToShortDateString()+", APR "+installmentPlan.APR.ToStringNetFx()+".";
			}
			else {
				List<string> listChanges=new List<string>();
				void add(string name,string valueOld,string valueNew) {
					if(valueOld!=valueNew) {
						listChanges.Add(name+" changed from "+valueOld+" to "+valueNew);
					}
				}
				add("Monthly payment",planOld.MonthlyPayment.ToStringNetFx("c"),installmentPlan.MonthlyPayment.ToStringNetFx("c"));
				add("Date of first payment",planOld.DateFirstPayment.ToShortDateString(),installmentPlan.DateFirstPayment.ToShortDateString());
				add("Date of agreement",planOld.DateAgreement.ToShortDateString(),installmentPlan.DateAgreement.ToShortDateString());
				add("APR",planOld.APR.ToStringNetFx(),installmentPlan.APR.ToStringNetFx());
				if((planOld.Note??"")!=(installmentPlan.Note??"")) {
					listChanges.Add("Note edited");
				}
				if(listChanges.Count==0) {
					return;
				}
				text="Installment plan "+installmentPlan.InstallmentPlanNum.ToString()+": "+string.Join(", ",listChanges)+".";
			}
			SecurityLogs.MakeLogEntry(EnumPermType.PayPlanEdit,installmentPlan.PatNum,text);//no FKey: this permission's is a PayPlanNum
		}

		#region Get Methods
		///<summary>Gets the installment plan for this family.  If none, returns null.</summary>
		public static InstallmentPlan GetOneForFam(long guarNum) {
			Meth.NoCheckMiddleTierRole();
			InstallmentPlan installPlan;
			if(GetForFams(new List<long> { guarNum }).TryGetValue(guarNum,out installPlan)) {
				return installPlan;
			}
			return null;
		}

		///<summary>Gets the installment plans for these families.  If there are none for a family, the guarantor will not be present in the dictionary.
		///</summary>
		///<returns>Dictionary where the key is the guarantor num and the value is the installment plan for the family.</returns>
		public static SerializableDictionary<long,InstallmentPlan> GetForFams(List<long> listGuarNums) {
			if(listGuarNums.Count==0) {
				return new SerializableDictionary<long,InstallmentPlan>();
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<SerializableDictionary<long,InstallmentPlan>>(MethodBase.GetCurrentMethod(),listGuarNums);
			}
			if(Api.Ledger.LedgerRows.IsOn()) {//PLAIN-READS
				return Api.Ledger.LedgerRows.GetInstallmentPlans(listGuarNums).GroupBy(x => x.PatNum).ToSerializableDictionary(x => x.Key,y => y.First());
			}
			string command="SELECT * FROM installmentplan WHERE PatNum IN("+string.Join(",",listGuarNums.Select(x => POut.Long(x)))+") ";
			return Crud.InstallmentPlanCrud.SelectMany(command)
				.GroupBy(x => x.PatNum)
				.ToSerializableDictionary(x => x.Key,y => y.First());//Only returning one installment plan per family.
		}

		///<summary>Gets the installment plans for these families.  If there are none for a family, the guarantor will not be present in the list.</summary>
		///<returns>A list of installment plans grouped by PatNum.</returns>
		public static List<InstallmentPlan> GetListForFams(List<long> listGuarNums) {
			if(listGuarNums.Count==0) {
				return new List<InstallmentPlan>();
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<InstallmentPlan>>(MethodBase.GetCurrentMethod(),listGuarNums);
			}
			string command="SELECT * FROM installmentplan WHERE PatNum IN("+string.Join(",",listGuarNums.Select(x => POut.Long(x)))+") ";
			List<InstallmentPlan> listInstallmentPlans=Crud.InstallmentPlanCrud.SelectMany(command).ToList();
			return listInstallmentPlans; //Only returning one installment plan per family.
		}

		///<summary>Gets the installment plans for a SuperFamily.  If none, returns empty list.</summary>
		public static List<InstallmentPlan> GetForSuperFam(long superFamNum) {
			Meth.NoCheckMiddleTierRole();
			List<InstallmentPlan> listPlans;
			if(GetForSuperFams(new List<long> { superFamNum }).TryGetValue(superFamNum,out listPlans)) {
				return listPlans;
			}
			return new List<InstallmentPlan>();
		}

		///<summary>Gets the installment plans for these  super families.  If there are none for a super family, the super family head will not be 
		///present in the dictionary.</summary>
		///<returns>Dictionary where the key is the super family head and the value is the installment plan for the super family.</returns>
		public static SerializableDictionary<long,List<InstallmentPlan>> GetForSuperFams(List<long> listSuperFamNums) {
			if(listSuperFamNums.Count==0) {
				return new SerializableDictionary<long,List<InstallmentPlan>>();
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<SerializableDictionary<long,List<InstallmentPlan>>>(MethodBase.GetCurrentMethod(),listSuperFamNums);
			}
			string command="SELECT installmentplan.*,patient.SuperFamily FROM installmentplan "
				+"INNER JOIN patient ON installmentplan.PatNum=patient.PatNum "
				+"WHERE patient.SuperFamily IN("+string.Join(",",listSuperFamNums.Select(x => POut.Long(x)))+") "
				+"AND patient.HasSuperBilling=1 "
				+"GROUP BY installmentplan.PatNum";
			if(DataConnection.DBtype!=DatabaseType.MySql) {
				command+=",installmentplan.InstallmentPlanNum,installmentplan.DateAgreement,installmentplan.DateFirstPayment"
					+",installmentplan.MonthlyPayment,installmentplan.APR,installmentplan.Note,patient.SuperFamily";
			}
			DataTable table=Db.GetTable(command);
			List<InstallmentPlan> listInstallmentPlans=Crud.InstallmentPlanCrud.TableToList(table);
			SerializableDictionary<long,List<InstallmentPlan>> dictPlans=new SerializableDictionary<long,List<InstallmentPlan>>();
			for(int i = 0;i<table.Rows.Count;i++) {
				long superFamNum=PIn.Long(table.Rows[i]["SuperFamily"].ToString());
				if(!dictPlans.ContainsKey(superFamNum)) {
					dictPlans.Add(superFamNum,new List<InstallmentPlan>());
				}
				dictPlans[superFamNum].Add(listInstallmentPlans[i]);
			}
			return dictPlans;
		}

		#endregion

		///<summary>Gets one InstallmentPlan from the db.</summary>
		public static InstallmentPlan GetOne(long installmentPlanNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				return Meth.GetObject<InstallmentPlan>(MethodBase.GetCurrentMethod(),installmentPlanNum);
			}
			if(Api.Ledger.LedgerRows.IsOn()) {//PLAIN-READS
				return installmentPlanNum<=0 ? null : Api.Rows.ApiRows.Get<InstallmentPlan>(installmentPlanNum);
			}
			return Crud.InstallmentPlanCrud.SelectOne(installmentPlanNum);
		}

		///<summary></summary>
		public static long Insert(InstallmentPlan installmentPlan){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				installmentPlan.InstallmentPlanNum=Meth.GetLong(MethodBase.GetCurrentMethod(),installmentPlan);
				return installmentPlan.InstallmentPlanNum;
			}
			installmentPlan.Note=VendorDirect.CardNote.WithoutCardNumbers(installmentPlan.Note,null);//api-ledger.md, section 9, number 77
			if(Api.Ledger.LedgerCalls.IsRouted()) {
				return Api.Rows.ApiRows.Insert(installmentPlan);//and its log line
			}
			return Crud.InstallmentPlanCrud.Insert(installmentPlan);
		}

		///<summary></summary>
		public static void Update(InstallmentPlan installmentPlan){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				Meth.GetVoid(MethodBase.GetCurrentMethod(),installmentPlan);
				return;
			}
			installmentPlan.Note=VendorDirect.CardNote.WithoutCardNumbers(installmentPlan.Note,null);
			if(Api.Ledger.LedgerCalls.IsRouted()) {
				Api.Rows.ApiRows.Update(installmentPlan);
				return;
			}
			Crud.InstallmentPlanCrud.Update(installmentPlan);
		}

		///<summary></summary>
		public static void Delete(long installmentPlanNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),installmentPlanNum);
				return;
			}
			if(Api.Ledger.LedgerCalls.IsRouted()) {
				Api.Rows.ApiRows.Delete(new InstallmentPlan { InstallmentPlanNum=installmentPlanNum });
				return;
			}
			string command= "DELETE FROM installmentplan WHERE InstallmentPlanNum = "+POut.Long(installmentPlanNum);
			Db.NonQ(command);
		}
	}
}