// What the tests of number 80 (docs/specs/api-ledger.md, section 9) share: a note as somebody types it and as it is stored. Published test numbers and a fictional member ID only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
namespace OpenPmsDentalTests {
	public static class TypedNoteCases {
		///<summary>A member ID whose digits look like a card number.</summary>
		public const string MemberId="XQZ4012888888881881";
		public const string Typed="Call 425-555-0123, card 4111 1111 1111 1111 0530 123, member ID "+MemberId+" (4012888888881881)";
		///<summary>For a patient with a plan of that member ID.</summary>
		public const string Stored="Call 425-555-0123, card XXXX XXXX XXXX 1111 0530 ***, member ID "+MemberId+" (4012888888881881)";
		///<summary>For anybody else.</summary>
		public const string StoredWithoutPlan="Call 425-555-0123, card XXXX XXXX XXXX 1111 0530 ***, member ID XQZXXXXXXXXXXXX1881 (XXXXXXXXXXXX1881)";
	}
}
