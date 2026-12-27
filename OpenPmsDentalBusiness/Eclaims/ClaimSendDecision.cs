// LEGACY-SEND, slice LS-0 (docs/port-notes/LEGACY-LS0.md, "Edit Claim, whoever sends"): what became of a send, and what Edit Claim does about it. Kept out
// of the window so that every case is tested without one.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable

namespace OpenPmsDentalBusiness.Eclaims {
	///<summary>What became of a send.</summary>
	public enum ClaimSendOutcome {
		///<summary>It did not go: refused, stopped, or cancelled at a question.</summary>
		NotSent,
		///<summary>It was handed over and nobody knows what became of it.</summary>
		NotKnown,
		Sent,
	}

	///<summary>What Edit Claim does after a send.</summary>
	public sealed class ClaimSendNext {
		///<summary>Write "Claim sent from Claim Edit Window." to the security log.</summary>
		public bool IsLogged;
		///<summary>Save the dates sent and resent.</summary>
		public bool IsDated;
		///<summary>Read the claim again and show it as it is stored now.</summary>
		public bool IsReadAgain;
		///<summary>Close as after a send.</summary>
		public bool IsClosed;
	}

	public static class ClaimSendDecision {
		public static ClaimSendOutcome GetOutcome(bool isSent,bool isUnconfirmed) {
			return isSent ? ClaimSendOutcome.Sent : isUnconfirmed ? ClaimSendOutcome.NotKnown : ClaimSendOutcome.NotSent;
		}

		///<summary>isSentByProgram: over the program's own connection; false when the OpenPMS API sent it, which writes the log line and the dates of
		///its sends itself. isResend: by Resend; isCorrection: a Correction Type other than the original. isReadOnly: the user may not change the
		///claim. isReceived: the claim was Received before; the API's plain send leaves such a claim's dates alone.</summary>
		public static ClaimSendNext GetNext(ClaimSendOutcome claimSendOutcome,bool isSentByProgram,bool isResend,bool isCorrection,bool isReadOnly,bool isReceived) {
			switch(claimSendOutcome) {
				case ClaimSendOutcome.Sent:
					return new ClaimSendNext {
						IsLogged=isSentByProgram,
						//The day of a resend is part of the send and no change of the claim, so it is kept for a user who may send but no longer change the claim too, as the API does.
						IsDated=isSentByProgram ? isResend || (isCorrection && !isReadOnly) : !isReadOnly && !isResend && isCorrection && isReceived,
						IsClosed=true,
					};
				case ClaimSendOutcome.NotKnown:
					//Closed, not left open: Cancel of a new claim deletes it, and the insurance may have it. The reason was shown.
					return new ClaimSendNext { IsClosed=true };
				default:
					//The API may have changed the claim before it refused.
					return new ClaimSendNext { IsReadAgain=!isSentByProgram };
			}
		}
	}
}
