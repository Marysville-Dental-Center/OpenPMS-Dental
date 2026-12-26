// MA-ROUTE-SECURITY (docs/specs/api-security-practice.md, 4.7): the stored form of a password typed in a window that saves with it. Each form is made with a random part, so it is made once for what
// was typed: a save that got no answer is then the same request again.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
namespace OpenPmsDentalBusiness.Api.SecurityArea {
	///<summary>One for each window. It keeps the stored form, never what was typed.</summary>
	public sealed class TypedPassword {
		private PasswordContainer? _passwordContainer;

		public PasswordContainer GetContainer(string password) {
			if(_passwordContainer==null || !Authentication.CheckPassword(password,_passwordContainer.Value)) {
				_passwordContainer=Authentication.GenerateLoginDetailsSHA512(password);
			}
			return _passwordContainer.Value;
		}
	}
}
