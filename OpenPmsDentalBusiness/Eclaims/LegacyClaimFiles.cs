// LEGACY-SEND with the claims read through the OpenPMS API (docs/port-notes/READS-RD6.md, section 18): the files that the API made for a batch of one of the program's own connections
// (beginLegacyClaimSend, WithFiles). The program only transports them: the folder, the file names, the line ends that a connection does not take, and the upload are its own. They are patient
// data: in no log and in no note on this computer, and gone with the send.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDentalBusiness.Eclaims {
	public static class LegacyClaimFiles {
		public const string TextNotGiven="The OpenPMS API did not give the files of these claims, so nothing was sent. Send them again.";

		///<summary>Whether one file holds the whole batch. Renaissance and the Dutch format have a file, or several, for each claim.</summary>
		private static bool IsOneForBatch(ElectronicClaimFormat electronicClaimFormat) {
			return !electronicClaimFormat.In(ElectronicClaimFormat.Renaissance,ElectronicClaimFormat.Dutch);
		}

		///<summary>Whether these are the whole batch's: one file for all of it, or at least one for each claim and none of another. Anything else is not handed over.</summary>
		public static bool AreWhole(ElectronicClaimFormat electronicClaimFormat,List<LegacyClaimFile>? listLegacyClaimFiles,IReadOnlyCollection<long> collectionClaimNums) {
			if(listLegacyClaimFiles==null || listLegacyClaimFiles.Count==0 || listLegacyClaimFiles.Exists(x => string.IsNullOrWhiteSpace(x.Text))) {
				return false;
			}
			if(IsOneForBatch(electronicClaimFormat)) {
				return listLegacyClaimFiles.Count==1 && listLegacyClaimFiles[0].ClaimNum==null;
			}
			return listLegacyClaimFiles.TrueForAll(x => x.ClaimNum!=null && collectionClaimNums.Contains(x.ClaimNum.Value))
				&& collectionClaimNums.All(x => listLegacyClaimFiles.Exists(y => y.ClaimNum==x));
		}

		///<summary>The claim's files, in their order.</summary>
		internal static List<string> GetTexts(List<LegacyClaimFile> listLegacyClaimFiles,long claimNum) {
			return listLegacyClaimFiles.FindAll(x => x.ClaimNum==claimNum).ConvertAll(x => x.Text);
		}
	}
}
