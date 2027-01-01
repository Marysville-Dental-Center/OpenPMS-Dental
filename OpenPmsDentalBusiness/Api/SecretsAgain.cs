// A save that changes the address of a server whose password is stored: the OpenPMS API doesn't send the stored password to another server by itself. It refuses the save and names the passwords it needs
// (409 secret_needed_again); the user types them, and the same save goes again with them. They are kept in memory for that save alone, and never logged.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenPmsDentalBusiness.Api {
	///<summary>One password that a save needs again.</summary>
	public sealed class SecretNeeded {
		///<summary>As the API names it (errors[].field): "Password", "Secrets.SftpPassword", or for a clinic "Secrets.SftpPassword.3".</summary>
		public string Field { get; }
		///<summary>The member of the save, or the description of a program link's setting, as it is stored.</summary>
		public string Name { get; }
		///<summary>The clinic of a program link's setting; 0 for the practice's.</summary>
		public long ClinicNum { get; }

		public SecretNeeded(string field) {
			Field=field;
			Name=field;
			if(!field.StartsWith(SecretsAgain.PREFIX_PROGRAM_LINK,StringComparison.Ordinal)) {
				return;
			}
			Name=field.Substring(SecretsAgain.PREFIX_PROGRAM_LINK.Length);
			int indexDot=Name.LastIndexOf('.');
			if(indexDot>0 && long.TryParse(Name.Substring(indexDot+1),NumberStyles.None,CultureInfo.InvariantCulture,out long clinicNum)) {
				ClinicNum=clinicNum;
				Name=Name.Substring(0,indexDot);
			}
		}
	}

	public static class SecretsAgain {
		public const string CODE_NEEDED="secret_needed_again";
		public const string PREFIX_PROGRAM_LINK="Secrets.";
		///<summary>savePreferences: the sign-ins of the electronic statements' service.</summary>
		public const string FIELD_EBILL_SIGN_INS="EbillSignIns";

		///<summary>Runs a save. funcSave gets the passwords typed so far, by SecretNeeded.Field, none at first. funcAsk asks the user for each of the passwords, in the same order; null is Cancel, and
		///ApiConfirmDeclinedException is thrown with nothing saved. A password that the API needs again although it was sent is not asked for a second time: the refusal stands. Without funcAsk every refusal
		///stands.</summary>
		public static T Save<T>(Func<IReadOnlyDictionary<string,string>,T> funcSave,Func<IReadOnlyList<SecretNeeded>,IReadOnlyList<string>?>? funcAsk) {
			Dictionary<string,string> dictTyped=new Dictionary<string,string>(StringComparer.Ordinal);
			while(true) {
				try {
					return funcSave(dictTyped);
				}
				catch(ApiException ex) when(CanAsk(ex,dictTyped,funcAsk)) {
					Ask(ex,dictTyped,funcAsk!);
				}
			}
		}

		internal static bool CanAsk(ApiException apiException,IReadOnlyDictionary<string,string> dictTyped,Func<IReadOnlyList<SecretNeeded>,IReadOnlyList<string>?>? funcAsk) {
			return funcAsk!=null && apiException.SecretsNeeded.Count>0 && !apiException.SecretsNeeded.Any(x => dictTyped.ContainsKey(x.Field));
		}

		internal static void Ask(ApiException apiException,Dictionary<string,string> dictTyped,Func<IReadOnlyList<SecretNeeded>,IReadOnlyList<string>?> funcAsk) {
			IReadOnlyList<string>? listTyped=funcAsk(apiException.SecretsNeeded);
			if(listTyped==null) {
				throw new SetupLists.ApiConfirmDeclinedException(apiException);
			}
			for(int i=0;i<apiException.SecretsNeeded.Count;i++) {
				dictTyped[apiException.SecretsNeeded[i].Field]=listTyped[i];
			}
		}

		///<summary>The passwords that a refusal names, bounded. A description comes as it is stored, with blanks and all.</summary>
		internal static IReadOnlyList<SecretNeeded> GetNeeded(Problem? problem) {
			return (problem?.Errors??new List<FieldError>()).Where(x => x!=null && !string.IsNullOrWhiteSpace(x.Field) && x.Field.Length<=300 && !x.Field.Any(char.IsControl))
				.Select(x => x.Field).Distinct(StringComparer.Ordinal).Take(ApiFieldError.MaxCount).Select(x => new SecretNeeded(x)).ToList();
		}
	}

	///<summary>By hand until the generated request has it.</summary>
	public partial class EmailAddressUpdate {
		///<summary>The password again, for a changed server; left out otherwise.</summary>
		public string? Password { get; set; }
	}

	///<summary>By hand until the generated request has it.</summary>
	public partial class SavePreferencesRequest {
		///<summary>EbillNum, UserName and Password of each stored sign-in, again, for a changed address of the statement service; left out otherwise.</summary>
		public System.Text.Json.Nodes.JsonArray? EbillSignIns { get; set; }
	}
}
