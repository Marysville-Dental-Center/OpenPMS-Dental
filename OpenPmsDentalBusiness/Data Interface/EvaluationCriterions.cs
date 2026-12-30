using System;
using System.Collections.Generic;
using System.Data;
using System.Reflection;
using System.Text;
using OpenPmsDentalBusiness.Api.Clinical;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class EvaluationCriterions{
		///<summary>Get all Criterion attached to an Evaluation.</summary>
		public static List<EvaluationCriterion> Refresh(long evaluationNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<EvaluationCriterion>>(MethodBase.GetCurrentMethod(),evaluationNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Clinical)) {//READS-SCHOOL
				SchoolSaves.GetEvaluation(evaluationNum,out List<EvaluationCriterion> listEvaluationCriterions,out _);
				return listEvaluationCriterions;
			}
			string command="SELECT * FROM evaluationcriterion WHERE EvaluationNum = "+POut.Long(evaluationNum);
			return Crud.EvaluationCriterionCrud.SelectMany(command);
		}

		///<summary>Gets one EvaluationCriterion from the db.</summary>
		public static EvaluationCriterion GetOne(long evaluationCriterionNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				return Meth.GetObject<EvaluationCriterion>(MethodBase.GetCurrentMethod(),evaluationCriterionNum);
			}
			return Crud.EvaluationCriterionCrud.SelectOne(evaluationCriterionNum);
		}

		///<summary></summary>
		public static long Insert(EvaluationCriterion evaluationCriterion){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				evaluationCriterion.EvaluationCriterionNum=Meth.GetLong(MethodBase.GetCurrentMethod(),evaluationCriterion);
				return evaluationCriterion.EvaluationCriterionNum;
			}
			ClinicalCalls.CheckDirect("EvaluationCriterions.Insert");//MA-ROUTE-CHART: SchoolSaves.SaveEvaluation
			return Crud.EvaluationCriterionCrud.Insert(evaluationCriterion);
		}

		///<summary></summary>
		public static void Update(EvaluationCriterion evaluationCriterion){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				Meth.GetVoid(MethodBase.GetCurrentMethod(),evaluationCriterion);
				return;
			}
			ClinicalCalls.CheckDirect("EvaluationCriterions.Update");
			Crud.EvaluationCriterionCrud.Update(evaluationCriterion);
		}

		///<summary></summary>
		public static void Delete(long evaluationCriterionNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),evaluationCriterionNum);
				return;
			}
			ClinicalCalls.CheckDirect("EvaluationCriterions.Delete");
			string command= "DELETE FROM evaluationcriterion WHERE EvaluationCriterionNum = "+POut.Long(evaluationCriterionNum);
			Db.NonQ(command);
		}
	}
}