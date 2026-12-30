// READS-CLINICAL (docs/port-notes/READS-CLINICAL.md, section 3): the rules for clinical decisions that hold for what is entered for a patient, from the OpenPMS API, matchEhrTriggers: one question for all that is
// entered together.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.Clinical {
	public static class RuleMatches {
		///<summary>As many as one question takes.</summary>
		private const int COUNT_MAX=200;

		///<summary>For each that is entered the rules that hold, in the same order; null for one that no rule concerns. Those entered are DiseaseDef, Medication, RxNorm, AllergyDef, EhrLabResult and Vitalsign.</summary>
		public static List<List<CDSIntervention>?> Get(long patNum,IReadOnlyList<object?> listEntered,bool isNew) {
			List<List<CDSIntervention>?> listRules=new List<List<CDSIntervention>?>(listEntered.Count);
			List<object> listAsked=listEntered.Where(x => x!=null).Select(x => x!).ToList();//one whose definition is gone concerns no rule
			Queue<List<CDSIntervention>?> queueAnswers=new Queue<List<CDSIntervention>?>();
			for(int i=0;i<listAsked.Count;i+=COUNT_MAX) {
				Ask(patNum,listAsked.Skip(i).Take(COUNT_MAX).Select(x => ToEntered(x,isNew)).ToList()).ForEach(queueAnswers.Enqueue);
			}
			foreach(object? entered in listEntered) {
				listRules.Add(entered==null ? null : queueAnswers.Dequeue());
			}
			return listRules;
		}

		private static List<List<CDSIntervention>?> Ask(long patNum,List<EnteredForRules> listItems) {
			ApiOperation apiOperation=ApiOperations.MatchEhrTriggers;
			JsonObject jsonObject=ClinicalCalls.GetSession().Send<JsonObject>(new ApiCall(apiOperation) { Body=new MatchEhrTriggersRequest { PatNum=patNum,Items=listItems } }).Value!;
			if(!(jsonObject["Items"] is JsonArray jsonArray) || jsonArray.Count!=listItems.Count) {
				throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"Items");
			}
			return jsonArray.Select(x => {
				JsonArray jsonArrayRules=(x?["Rules"] as JsonArray)??throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"Rules");
				return jsonArrayRules.Count==0 ? null : jsonArrayRules.Select(y => ToIntervention((y as JsonObject)??throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"Rules"),apiOperation)).ToList();
			}).ToList();
		}

		private static CDSIntervention ToIntervention(JsonObject jsonObject,ApiOperation apiOperation) {
			JsonArray jsonArrayReferences=(jsonObject["References"] as JsonArray)??throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"References");
			return new CDSIntervention {
				EhrTrigger=ClinicalCalls.ToRow<EhrTrigger>((jsonObject["EhrTrigger"] as JsonObject)??throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"EhrTrigger"),apiOperation),
				InterventionMessage=(string?)jsonObject["InterventionMessage"]??"",
				TriggerObjects=jsonArrayReferences.Select(x => new KnowledgeRequest { Type=(string?)x!["Type"]??"",Code=(string?)x["Code"]??"",Description=(string?)x["Description"]??"",
					CodeSystem=Enum.TryParse((string?)x["CodeSystem"],out CodeSyst codeSyst) ? codeSyst : CodeSyst.None }).ToList() };
		}

		private static EnteredForRules ToEntered(object entered,bool isNew) {
			EnteredForRules enteredForRules=entered switch {
				DiseaseDef diseaseDef => new EnteredForRules { Kind="Problem",DiseaseDefNum=diseaseDef.DiseaseDefNum },
				Medication medication => new EnteredForRules { Kind="Medication",MedicationNum=medication.MedicationNum },
				RxNorm rxNorm => new EnteredForRules { Kind="RxNorm",RxCui=long.Parse(rxNorm.RxCui,CultureInfo.InvariantCulture) },
				AllergyDef allergyDef => new EnteredForRules { Kind="Allergy",AllergyDefNum=allergyDef.AllergyDefNum },
				EhrLabResult { EhrLabResultNum: 0 } ehrLabResult => new EnteredForRules { Kind="LabResult",ObservationIdentifierID=ehrLabResult.ObservationIdentifierID,
					ObservationIdentifierIDAlt=ehrLabResult.ObservationIdentifierIDAlt,ObservationIdentifierText=ehrLabResult.ObservationIdentifierText,ObservationIdentifierTextAlt=ehrLabResult.ObservationIdentifierTextAlt,
					ObservationIdentifierTextOriginal=ehrLabResult.ObservationIdentifierTextOriginal },
				EhrLabResult ehrLabResult => new EnteredForRules { Kind="LabResult",EhrLabResultNum=ehrLabResult.EhrLabResultNum },
				Vitalsign vitalsign => new EnteredForRules { Kind="VitalSign",Height=Convert.ToDecimal(vitalsign.Height),Weight=Convert.ToDecimal(vitalsign.Weight) },
				_ => throw new ArgumentException("No rule is asked for "+entered.GetType().Name,nameof(entered)),
			};
			if(isNew && !(entered is Vitalsign)) {//one that is entered always counts
				enteredForRules.IsNew=true;
			}
			return enteredForRules;
		}
	}
}
