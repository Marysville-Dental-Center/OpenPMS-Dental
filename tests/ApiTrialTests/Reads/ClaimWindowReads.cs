// READS-G10: the claim windows (docs/port-notes/READS-RD6.md, part 2): what Edit Claim shows of a claim, and every text of a claim's form as it is printed.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Reflection;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ClaimsArea;
using DbClaim=OpenPmsDentalBusiness.Claim;
using DbClaimProc=OpenPmsDentalBusiness.ClaimProc;
using DbInsPlan=OpenPmsDentalBusiness.InsPlan;
using DbInsSub=OpenPmsDentalBusiness.InsSub;
using DbPatient=OpenPmsDentalBusiness.Patient;
using DbProcedure=OpenPmsDentalBusiness.Procedure;
using ClaimEditData=OpenPmsDentalBusiness.Api.ClaimsArea.ClaimEditData;

namespace ApiTrialTests.Reads {
	public static class ClaimWindowReads {
		private const string TABLE=ReadResult.NAME+".";
		private const int PAGES_MAX=50;

		public static IEnumerable<ReadTrial> Get() {
			yield return new ReadTrial("Edit Claim") { Covers=new[] { "ClaimEdit.GetLoadData" },Operations=new[] { ApiOperations.GetClaimEdit },Rights=new[] { EnumPermType.ClaimView },
				Cases=x => GetClaimNums(x).Select(claimNum => new ReadCase("ClaimNum "+claimNum,() => ShowDirect(claimNum),() => ShowRouted(claimNum)) { Rules=new ReadRules {
					Keys={ [TABLE+"Claim"]="ClaimNum",[TABLE+"Attachments"]="ClaimAttachNum",[TABLE+"PatPlans"]="PatPlanNum",[TABLE+"InsSubs"]="InsSubNum",[TABLE+"InsPlans"]="PlanNum",[TABLE+"ClaimProcs"]="ClaimProcNum",
						[TABLE+"OtherClaimProcs"]="ClaimProcNum",[TABLE+"Procedures"]="ProcNum",[TABLE+"Trackings"]="ClaimTrackingNum",[TABLE+"Payments"]="ClaimPaymentNum",[TABLE+"Facts"]="Fact" },
					//The window sorts them itself, or finds them by number
					TablesWithoutOrder=new[] { TABLE+"InsSubs",TABLE+"InsPlans",TABLE+"OtherClaimProcs",TABLE+"Procedures" } } }) };
			yield return new ReadTrial("A claim's form") { Operations=new[] { ApiOperations.FillClaimForms },Rights=new[] { EnumPermType.ClaimSend,EnumPermType.InsPayCreate },
				Cases=x => GetClaimNums(x).Select(claimNum => new ReadCase("ClaimNum "+claimNum,() => FillDirect(claimNum),() => ToTable(ClaimFormFills.Read(new[] { claimNum })[claimNum])) {
					Rules=new ReadRules { Keys={ [ReadResult.NAME]="Page,ClaimFormItemNum" } } }) };
		}

		///<summary>A few of each kind. A claim whose patient or plan is gone is none of them: the window names that and closes.</summary>
		internal static List<long> GetClaimNums(ReadData readData) {
			List<long> listClaimNums=new List<long>();
			const string FROM="SELECT claim.ClaimNum FROM claim INNER JOIN patient ON patient.PatNum=claim.PatNum INNER JOIN insplan ON insplan.PlanNum=claim.PlanNum INNER JOIN inssub ON inssub.InsSubNum=claim.InsSubNum ";
			void Add(string command) => listClaimNums.AddRange(readData.GetNums(FROM+command));
			foreach(string claimType in new[] { "P","S","Other","Cap","PreAuth" }) {
				Add("WHERE claim.ClaimType='"+claimType+"' ORDER BY claim.ClaimNum DESC LIMIT 2");
			}
			foreach(string claimStatus in new[] { "U","H","W","S","R","I" }) {
				Add("WHERE claim.ClaimStatus='"+claimStatus+"' ORDER BY claim.ClaimNum DESC LIMIT 1");
			}
			//With the most rows, attachments, history and payments
			foreach(string table in new[] { "claimproc","claimattach","claimtracking" }) {
				Add("INNER JOIN "+table+" t ON t.ClaimNum=claim.ClaimNum GROUP BY claim.ClaimNum ORDER BY COUNT(*) DESC,claim.ClaimNum LIMIT 2");
			}
			Add("INNER JOIN claimproc t ON t.ClaimNum=claim.ClaimNum WHERE t.ClaimPaymentNum>0 GROUP BY claim.ClaimNum ORDER BY COUNT(DISTINCT t.ClaimPaymentNum) DESC,claim.ClaimNum LIMIT 2");
			//A row by total, a transfer, a medical claim, one with a lab procedure, one whose coverage the patient has no more, one with a subscriber of another family, and the oldest
			Add("INNER JOIN claimproc t ON t.ClaimNum=claim.ClaimNum WHERE t.ProcNum=0 ORDER BY claim.ClaimNum DESC LIMIT 1");
			Add("INNER JOIN claimproc t ON t.ClaimNum=claim.ClaimNum WHERE t.IsTransfer=1 ORDER BY claim.ClaimNum DESC LIMIT 1");
			Add("WHERE claim.MedType>0 ORDER BY claim.ClaimNum DESC LIMIT 2");
			Add("INNER JOIN claimproc t ON t.ClaimNum=claim.ClaimNum INNER JOIN procedurelog lab ON lab.ProcNumLab=t.ProcNum WHERE t.ProcNum>0 AND lab.ProcStatus!="+(int)ProcStat.D+" ORDER BY claim.ClaimNum DESC LIMIT 1");
			Add("LEFT JOIN patplan t ON t.PatNum=claim.PatNum AND t.InsSubNum=claim.InsSubNum WHERE t.PatPlanNum IS NULL ORDER BY claim.ClaimNum DESC LIMIT 2");
			Add("INNER JOIN patient subscriber ON subscriber.PatNum=inssub.Subscriber WHERE subscriber.Guarantor!=patient.Guarantor ORDER BY claim.ClaimNum DESC LIMIT 1");
			Add("ORDER BY claim.ClaimNum LIMIT 1");
			return listClaimNums.Distinct().ToList();
		}

		#region Edit Claim
		///<summary>What the window takes from the patient's whole rows: those of the claim's procedures, and the coverages that the patient has or the claim names.</summary>
		private static DataSet ShowDirect(long claimNum) {
			DbClaim claim=Claims.GetClaim(claimNum);
			DbPatient patient=Patients.GetPat(claim.PatNum);
			ClaimEdit.LoadData loadData=ClaimEdit.GetLoadData(patient,Patients.GetFamily(claim.PatNum),claim);
			HashSet<long> hashSetProcNums=new HashSet<long>(loadData.ListClaimProcs.Where(x => x.ClaimNum==claimNum && x.ProcNum!=0).Select(x => x.ProcNum));
			hashSetProcNums.UnionWith(loadData.ListProcs.Where(x => x.ProcNumLab!=0 && hashSetProcNums.Contains(x.ProcNumLab)).Select(x => x.ProcNum).ToList());
			List<long> listInsSubNums=loadData.ListPatPlans.Select(x => x.InsSubNum).Append(claim.InsSubNum).Append(claim.InsSubNum2).Distinct().ToList();
			List<long> listPlanNums=listInsSubNums.Select(x => loadData.ListInsSubs.Find(y => y.InsSubNum==x)?.PlanNum??0).Append(claim.PlanNum).Append(claim.PlanNum2).Distinct().ToList();
			loadData.ListClaimProcs.RemoveAll(x => x.ClaimNum!=claimNum && !hashSetProcNums.Contains(x.ProcNum));
			loadData.ListProcs.RemoveAll(x => !hashSetProcNums.Contains(x.ProcNum));
			loadData.ListInsSubs.RemoveAll(x => !listInsSubNums.Contains(x.InsSubNum));
			loadData.ListInsPlans.RemoveAll(x => !listPlanNums.Contains(x.PlanNum));
			loadData.ListMissingTeeth=ToothInitials.GetMissingOrHiddenTeeth(loadData.ListToothInitials);
			return Show(claim,loadData,EobAttaches.ExistsForPreAuth(claimNum));
		}

		private static DataSet ShowRouted(long claimNum) {
			ClaimEditData claimEditData=ClaimReads.Read(claimNum)??throw new InvalidOperationException("Claim "+claimNum+" is gone.");
			return Show(claimEditData.Claim,claimEditData.LoadData,claimEditData.HasPreAuthEob);
		}

		private static DataSet Show(DbClaim claim,ClaimEdit.LoadData loadData,bool hasPreAuthEob) {
			DataSet dataSet=new DataSet();
			dataSet.Tables.Add(FamilyReads.MakeRows("Claim",new[] { claim }));
			dataSet.Tables.Add(FamilyReads.MakeRows("Attachments",claim.Attachments));
			dataSet.Tables.Add(FamilyReads.MakeRows("PatPlans",loadData.ListPatPlans));
			dataSet.Tables.Add(FamilyReads.MakeRows<DbInsSub>("InsSubs",loadData.ListInsSubs));
			dataSet.Tables.Add(FamilyReads.MakeRows<DbInsPlan>("InsPlans",loadData.ListInsPlans));
			dataSet.Tables.Add(FamilyReads.MakeRows<DbClaimProc>("ClaimProcs",loadData.ListClaimProcs.Where(x => x.ClaimNum==claim.ClaimNum).OrderBy(x => x.LineNumber).ThenBy(x => x.ClaimProcNum)));
			dataSet.Tables.Add(FamilyReads.MakeRows<DbClaimProc>("OtherClaimProcs",loadData.ListClaimProcs.Where(x => x.ClaimNum!=claim.ClaimNum)));
			dataSet.Tables.Add(FamilyReads.MakeRows<DbProcedure>("Procedures",loadData.ListProcs));
			dataSet.Tables.Add(FamilyReads.MakeRows("ValueCodes",loadData.ListClaimValCodes));
			dataSet.Tables.Add(FamilyReads.MakeRows("ConditionCodes",new[] { loadData.ClaimCondCodeLogCur }));
			dataSet.Tables.Add(FamilyReads.MakeRows("Trackings",loadData.ListCustomStatusEntries));
			DataTable tablePayments=loadData.TablePayments.Copy();
			tablePayments.TableName="Payments";
			dataSet.Tables.Add(tablePayments);
			DataTable tableFacts=new DataTable("Facts") { Columns={ "Fact","Value" } };
			tableFacts.Rows.Add("numbers of the paper form of 2006",claim.AttachedImages+", "+claim.AttachedModels);
			tableFacts.Rows.Add("missing teeth",string.Join(",",loadData.ListMissingTeeth.OrderBy(x => x,StringComparer.Ordinal)));
			tableFacts.Rows.Add("an EOB is attached to the preauthorization",hasPreAuthEob);
			dataSet.Tables.Add(tableFacts);
			return dataSet;
		}
		#endregion Edit Claim

		#region A claim's form
		///<summary>As the window fills it for the printer, page by page.</summary>
		private static DataTable FillDirect(long claimNum) {
			DbClaim claim=Claims.GetClaim(claimNum);
			List<string[]> listPages=new List<string[]>();
			ClaimForm? claimForm=null;
			List<string> listSaid=SideHost.RunInWindows(new Dictionary<string,Action<System.Windows.Forms.Form>>(),() => {
				using FormClaimPrint formClaimPrint=new FormClaimPrint { PatNum=claim.PatNum,ClaimNum=claimNum,ClaimFormCur=null };
				for(int i=0;i==0 || i<GetField<int>(formClaimPrint,"_totalPages");i++) {
					if(i>=PAGES_MAX) {
						throw new InvalidOperationException("The form of claim "+claimNum+" does not end.");
					}
					typeof(FormClaimPrint).GetField("_pagesPrinted",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(formClaimPrint,i);
					if(!(bool)typeof(FormClaimPrint).GetMethod("FillPage",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(formClaimPrint,null)!) {
						return;//it said why
					}
					listPages.Add(GetField<string[]>(formClaimPrint,"_stringArrayDisplay").Select(x => x??"").ToArray());
				}
				claimForm=formClaimPrint.ClaimFormCur;
			});
			return claimForm==null ? ToTable(new ClaimFormFilledIn(claimNum,string.Join(" | ",listSaid))) : ToTable(new ClaimFormFilledIn(claimNum,claimForm,listPages));
		}

		private static T GetField<T>(FormClaimPrint formClaimPrint,string name) {
			return (T)typeof(FormClaimPrint).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(formClaimPrint)!;
		}

		///<summary>A row for each place that has a text of its own; a picture has none. What cannot be filled is one row without a place, whatever its words.</summary>
		private static DataTable ToTable(ClaimFormFilledIn claimFormFilledIn) {
			DataTable table=new DataTable { Columns={ "Page","ClaimFormItemNum","FieldName","XPos","YPos","Text" } };
			if(claimFormFilledIn.Form==null) {
				table.Rows.Add(0,0,"","","","not filled");
				return table;
			}
			for(int i=0;i<claimFormFilledIn.ListPages.Count;i++) {
				foreach((ClaimFormItem claimFormItem,string text) in claimFormFilledIn.Form.Items.Select((x,index) => (x,claimFormFilledIn.ListPages[i][index])).Where(x => x.x.ImageFileName=="")
					.OrderBy(x => x.x.ClaimFormItemNum))
				{
					table.Rows.Add(i+1,claimFormItem.ClaimFormItemNum,claimFormItem.FieldName,ReadResult.ToText(claimFormItem.XPos),ReadResult.ToText(claimFormItem.YPos),text);
				}
			}
			return table;
		}
		#endregion A claim's form
	}
}
