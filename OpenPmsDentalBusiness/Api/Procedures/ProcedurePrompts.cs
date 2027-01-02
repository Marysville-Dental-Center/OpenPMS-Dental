// MA-ROUTE-PROC (docs/specs/api-procedures.md, 4.1): the questions Edit Procedure asks before it saves are the API's questions too, in the same words. An
// answer the user has given to the window is sent with the save, so that nobody is asked twice.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;

namespace OpenPmsDentalBusiness.Api.Procs {
	///<summary>The Yes answers of one save of a window.</summary>
	public sealed class ProcedurePrompts {
		public const string TextAdjustmentsDeleted="This procedure has adjustments attached to it. Changing the status from completed will delete any adjustments for the procedure. Continue?";
		private static readonly Dictionary<string,string> _dictCodes=new Dictionary<string,string>(StringComparer.Ordinal) {
			["Drug quantity and unit are not entered.  Continue anyway?"]="drug_quantity",
			["Prosthesis date not entered. Continue anyway?"]="prosthesis_date",
			["At least one type code should be checked for prosthesis.  Continue anyway?"]="prosthesis_type",//Canada
			["The provider for the associated payment splits will be changed to match the provider on the procedure. Continue?"]="split_provider",
			["The provider for the associated adjustments will be changed to match the provider on the procedure. Continue?"]="adjustment_provider",
			[TextAdjustmentsDeleted]="adjustments_deleted",
		};
		private readonly string _translationSource;
		public Dictionary<string,string> Answers { get; }=new Dictionary<string,string>(StringComparer.Ordinal);

		///<summary>The window's or the Chart's own question, translated, has No as its default, as the API's of the same code (QuestionDefaults).</summary>
		public static bool IsDefaultNo(string msg) {
			return msg==TextAdjustmentsDeleted || msg==Lans.g("FormProcEdit",TextAdjustmentsDeleted) || msg==Lans.g("ControlChart",TextAdjustmentsDeleted);
		}

		public ProcedurePrompts(string translationSource) {
			_translationSource=translationSource;
		}

		///<summary>The window's own prompt, with a Yes kept under the question's code. The text is the one shown, translated.</summary>
		public Func<string,bool> Keep(Func<string,bool> funcYesNoPrompt) {
			return msg => {
				if(!funcYesNoPrompt(msg)) {
					return false;
				}
				foreach(KeyValuePair<string,string> keyValuePair in _dictCodes) {
					if(msg==keyValuePair.Key || msg==Lans.g(_translationSource,keyValuePair.Key)) {
						Answers[keyValuePair.Value]=ProcedureCalls.Yes;
					}
				}
				return true;
			};
		}
	}
}
