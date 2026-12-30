// ANS-ACCESS (docs/port-notes/ANS-ACCESS.md): the start password a new user gets when none is typed. It is random, shown once to whoever makes the user, and
// must be changed at the first log on. Only its salted hash is stored; it is never logged.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace OpenPmsDentalBusiness {
	///<summary>Once people sign in with Windows accounts only (docs/specs/api-reads.md, 8.6) no new user has a password that anybody knows: the random one is stored, never shown, and nobody has to change it.
	///FALLBACK until saveUserod.PasswordHash, and the same of copyUserod, createProviderUsers and saveProvider, may be left out for a new user: then nothing is made and nothing is sent.</summary>
	public static class StartPasswords {
		///<summary>Letters and digits that are not taken for one another, on paper or read aloud: no vowels (so no words either), no b, g, l, m, q, s, v, y or z, no
		///0 or 1.</summary>
		private const string LETTERS="cdfhjknprtwx";
		private const string DIGITS="23456789";
		private const int COUNT_GROUPS=3;

		///<summary>Three groups of three letters, the first a capital, and a digit, such as "Kdt4-Rfx7-Hpc3". It has everything a strong password needs, whatever the
		///settings ask for.</summary>
		public static string Create() {
			Meth.NoCheckMiddleTierRole();
			StringBuilder stringBuilder=new StringBuilder();
			for(int i=0;i<COUNT_GROUPS;i++) {
				if(i>0) {
					stringBuilder.Append('-');
				}
				stringBuilder.Append(char.ToUpperInvariant(Pick(LETTERS)));
				stringBuilder.Append(Pick(LETTERS));
				stringBuilder.Append(Pick(LETTERS));
				stringBuilder.Append(Pick(DIGITS));
			}
			return stringBuilder.ToString();
		}

		private static char Pick(string characters) {
			return characters[RandomNumberGenerator.GetInt32(characters.Length)];
		}

		///<summary>Gives the user, who is not saved here, a start password they must change at the first log on. Returns it for GetText.</summary>
		public static string GiveTo(Userod userod) {
			Meth.NoCheckMiddleTierRole();
			string password=Create();
			GiveTo(userod,GetContainer(password));
			return password;
		}

		///<summary>The same with a start password made before (Create, GetContainer).</summary>
		public static void GiveTo(Userod userod,PasswordContainer passwordContainer) {
			Meth.NoCheckMiddleTierRole();
			userod.SetPassword(passwordContainer);
			userod.PasswordIsStrong=true;
			userod.IsPasswordResetRequired=!DomainLogin.IsWindowsAccountsOnly;
		}

		///<summary>As the log on window checks it: eClinicalWorks has a hash of its own.</summary>
		public static PasswordContainer GetContainer(string password) {
			Meth.NoCheckMiddleTierRole();
			return Authentication.GenerateLoginDetails(password,!DomainLogin.IsWindowsAccountsOnly && Programs.UsingEcwTightOrFullMode() ? HashTypes.MD5_ECW : HashTypes.SHA3_512);
		}

		///<summary>For the window that shows them once: what to do with them, then a line for each user.</summary>
		public static string GetText(IEnumerable<(string userName,string password)> enumerablePasswords) {
			Meth.NoCheckMiddleTierRole();
			return Lans.g("StartPasswords","Give each user their start password. It is shown only now, and it must be changed at the first log on.")+"\r\n\r\n"
				+string.Join("\r\n",enumerablePasswords.Select(x => x.userName+": "+x.password))+"\r\n";
		}
	}
}
