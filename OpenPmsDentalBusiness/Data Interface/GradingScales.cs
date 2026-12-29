using System;
using System.Collections.Generic;
using System.Data;
using System.Reflection;
using System.Text;
using OpenPmsDentalBusiness.Api.Clinical;
using System.Linq;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.PatientsArea;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class GradingScales{
		///<summary></summary>
		public static List<GradingScale> RefreshList(){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<GradingScale>>(MethodBase.GetCurrentMethod());
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Clinical)) {//READS-SETUP
				return ApiRows.List<GradingScale>();
			}
			string command="SELECT * FROM gradingscale ";
			return Crud.GradingScaleCrud.SelectMany(command);
		}

		///<summary>Gets one GradingScale from the db.</summary>
		public static GradingScale GetOne(long gradingScaleNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				return Meth.GetObject<GradingScale>(MethodBase.GetCurrentMethod(),gradingScaleNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Clinical)) {//READS-SETUP
				return ApiRows.Get<GradingScale>(gradingScaleNum);
			}
			return Crud.GradingScaleCrud.SelectOne(gradingScaleNum);
		}

		///<summary>These scales by one question, whatever their number. None for a scale that is gone.</summary>
		public static List<GradingScale> GetMany(List<long> listGradingScaleNums) {
			if(listGradingScaleNums.Count==0) {
				return new List<GradingScale>();
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<GradingScale>>(MethodBase.GetCurrentMethod(),listGradingScaleNums);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Clinical)) {//READS-SETUP
				return ApiRows.List<GradingScale>().Where(x => listGradingScaleNums.Contains(x.GradingScaleNum)).ToList();
			}
			string command="SELECT * FROM gradingscale WHERE GradingScaleNum IN("+string.Join(",",listGradingScaleNums.Select(x => POut.Long(x)))+")";
			return Crud.GradingScaleCrud.SelectMany(command);
		}

		public static bool IsDupicateDescription(GradingScale gradingScale) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetBool(MethodBase.GetCurrentMethod(),gradingScale);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Clinical)) {//READS-SETUP
				return ApiRows.List<GradingScale>().Exists(x => x.GradingScaleNum!=gradingScale.GradingScaleNum && DatabaseText.IsSame(x.Description,gradingScale.Description));
			}
			string command="SELECT COUNT(*) FROM gradingscale WHERE Description = '"+POut.String(gradingScale.Description)+"' "
				+"AND GradingScaleNum != "+POut.Long(gradingScale.GradingScaleNum);
			int count=PIn.Int(Db.GetCount(command));
			if(count>0) {
				return true;
			}
			return false;
		}

		public static bool IsInUseByEvaluation(GradingScale gradingScale) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetBool(MethodBase.GetCurrentMethod(),gradingScale);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Clinical)) {//READS-SCHOOL
				return Api.SetupLists.SchoolReads.IsGradingScaleInUse(gradingScale.GradingScaleNum);
			}
			string command="SELECT (SELECT COUNT(*) FROM evaluation WHERE GradingScaleNum = "+POut.Long(gradingScale.GradingScaleNum)+") "
				+"+(SELECT COUNT(*) FROM evaluationcriterion WHERE GradingScaleNum = "+POut.Long(gradingScale.GradingScaleNum)+")";
			int count=PIn.Int(Db.GetCount(command));
			if(count>0) {
				return true;
			}
			return false;
		}

		///<summary></summary>
		public static long Insert(GradingScale gradingScale){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				gradingScale.GradingScaleNum=Meth.GetLong(MethodBase.GetCurrentMethod(),gradingScale);
				return gradingScale.GradingScaleNum;
			}
			ClinicalCalls.CheckDirect("GradingScales.Insert");//MA-ROUTE-CHART: SchoolSaves.SaveGradingScale
			return Crud.GradingScaleCrud.Insert(gradingScale);
		}

		///<summary></summary>
		public static void Update(GradingScale gradingScale){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				Meth.GetVoid(MethodBase.GetCurrentMethod(),gradingScale);
				return;
			}
			ClinicalCalls.CheckDirect("GradingScales.Update");
			Crud.GradingScaleCrud.Update(gradingScale);
		}

		///<summary>Also deletes attached GradeScaleItems.  Will throw an error if GradeScale is in use.  Be sure to surround with try-catch.</summary>
		public static void Delete(long gradingScaleNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),gradingScaleNum);
				return;
			}
			if(ClinicalCalls.IsRouted()) {//MA-ROUTE-CHART: with its grades
				try {
					HealthSaves.DeleteRow<GradingScale>(gradingScaleNum);
				}
				catch(Api.ApiInUseException ex) when(ex.UsedByKinds.Count>0) {
					throw new ApplicationException(Lans.g("GradingScaleEdit","Grading scale is in use by")+": "+string.Join(", ",ex.UsedByKinds.Select(x => x.kind)),ex);
				}
				return;
			}
			string error="";
			string command="SELECT COUNT(*) FROM evaluationdef WHERE GradingScaleNum="+POut.Long(gradingScaleNum);
			if(Db.GetCount(command)!="0") {
				error+=" EvaluationDef,";
			}
			command="SELECT COUNT(*) FROM evaluationcriteriondef WHERE GradingScaleNum="+POut.Long(gradingScaleNum);
			if(Db.GetCount(command)!="0") {
				error+=" EvaluationCriterionDef,";
			}
			command="SELECT COUNT(*) FROM evaluation WHERE GradingScaleNum="+POut.Long(gradingScaleNum);
			if(Db.GetCount(command)!="0") {
				error+=" Evaluation,";
			}
			command="SELECT COUNT(*) FROM evaluationcriterion WHERE GradingScaleNum="+POut.Long(gradingScaleNum);
			if(Db.GetCount(command)!="0") {
				error+=" EvaluationCriterion,";
			}
			if(error!="") {
				throw new ApplicationException(Lans.g("GradingScaleEdit","Grading scale is in use by")+":"+error.TrimEnd(','));
			}
			GradingScaleItems.DeleteAllByGradingScale(gradingScaleNum);
			command= "DELETE FROM gradingscale WHERE GradingScaleNum = "+POut.Long(gradingScaleNum);
			Db.NonQ(command);
		}
	}
}