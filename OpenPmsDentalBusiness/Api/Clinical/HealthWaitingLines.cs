// What a patient answered on an eForm about allergies, problems and medications, and a person still has to look at: the server keeps it as long as that is so (HealthWaiting of getMedicalHistory and getChartModule).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.Api.Clinical {
	public enum HealthWaitingKind {
		Allergies,
		Problems,
		Medications,
	}

	///<summary>One form's answers of one kind, in a line beside the patient's list. The names are the patient's answers: on the screen only, in no log.</summary>
	public sealed class HealthWaitingLine {
		public string Text { get; }
		///<summary>0 when the answer does not say which form: then there is only the number.</summary>
		public long EFormNum { get; }

		public HealthWaitingLine(string text,long eFormNum) {
			Text=text;
			EFormNum=eFormNum;
		}
	}

	public static class HealthWaitingLines {
		private const string LAN="HealthWaiting";

		///<summary>The newest form first. Empty when nothing waits, and from a server that does not say it.</summary>
		public static List<HealthWaitingLine> Get(HealthWaiting? healthWaiting,HealthWaitingKind healthWaitingKind) {
			if(healthWaiting==null) {
				return new List<HealthWaitingLine>();
			}
			(int count,Func<HealthWaitingForm,List<HealthWaitingAnswer>> funcGetAnswers)=healthWaitingKind switch {
				HealthWaitingKind.Allergies => (healthWaiting.Allergies,x => x.Allergies),
				HealthWaitingKind.Problems => (healthWaiting.Problems,x => x.Problems),
				_ => (healthWaiting.Medications,(Func<HealthWaitingForm,List<HealthWaitingAnswer>>)(x => x.Medications)),
			};
			List<HealthWaitingLine> listLines=(healthWaiting.Forms??new List<HealthWaitingForm>()).Where(x => funcGetAnswers(x).Count>0).OrderByDescending(x => x.DateTimeShown)
				.Select(x => new HealthWaitingLine((x.DateTimeShown==null ? Lans.g(LAN,"On a form") : Lans.g(LAN,"On the form of")+" "+PracticeClock.FromApi(x.DateTimeShown).ToShortDateString())+", "+Lans.g(LAN,"to look at")+": "
					+string.Join(", ",funcGetAnswers(x).ConvertAll(y => GetText(y,healthWaitingKind)).Distinct()),x.EFormNum)).ToList();
			if(listLines.Count==0 && count>0) {
				listLines.Add(new HealthWaitingLine(Lans.g(LAN,"Answers of a form to look at")+": "+count,0));
			}
			return listLines;
		}

		///<summary>The name with why it waits. A reason that this version does not know is shown as the server has it.</summary>
		private static string GetText(HealthWaitingAnswer healthWaitingAnswer,HealthWaitingKind healthWaitingKind) {
			string name=string.IsNullOrWhiteSpace(healthWaitingAnswer.Name) ? Lans.g(LAN,"an entry without a name") : healthWaitingAnswer.Name.Trim();
			string reason="";
			switch(healthWaitingAnswer.Reason) {
				case "not_in_list":
				case "almost_in_list":
					reason=(healthWaitingAnswer.AllergyNum??healthWaitingAnswer.DiseaseNum??0)!=0 ? Lans.g(LAN,"added as Other") : Lans.g(LAN,"not added");
					break;
				case "would_make_inactive":
				case "none_while_active":
					reason=Lans.g(LAN,"the form says no");
					break;
				case "not_on_form":
					reason=Lans.g(LAN,"not on the form");
					break;
				case "none_and_named":
					reason=Lans.g(LAN,healthWaitingKind==HealthWaitingKind.Allergies ? "the form also says: no allergies" : healthWaitingKind==HealthWaitingKind.Problems ? "the form also says: no problems"
						: "the form also says: no medications");
					if(string.IsNullOrWhiteSpace(healthWaitingAnswer.Name)) {
						return "("+reason+")";//None itself waits: no entry of the patient
					}
					break;
				case "newer_in_chart":
					reason=Lans.g(LAN,"changed in the chart after the form was filled out");
					break;
				case "by_hand":
					reason=Lans.g(LAN,"to be decided");
					break;
				case "other":
				case "":
					break;//the name, or that there is none, says it
				default:
					reason=healthWaitingAnswer.Reason.Replace('_',' ');
					break;
			}
			if(!string.IsNullOrWhiteSpace(healthWaitingAnswer.Likely?.Name)) {
				reason+=(reason=="" ? "" : ", ")+Lans.g(LAN,"maybe")+" "+healthWaitingAnswer.Likely!.Name.Trim();
			}
			return reason=="" ? name : name+" ("+reason+")";
		}
	}
}
