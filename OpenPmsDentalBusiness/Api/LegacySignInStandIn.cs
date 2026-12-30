// LEGACY-SEND (docs/specs/legacy-claims-sending.md, section 6.6): STAND-IN for members of the OpenPMS API that the generated client does not have yet: WithSignIn, SignIn and Connection of the two
// begins, and what beginLegacyRequest takes besides. The client that brings them makes the members here a compile error (declared twice): then delete this file, and let LegacyRequests.IsWithSignIn
// ask the switches. Until then nothing asks for them.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Text.Json.Serialization;

namespace OpenPmsDentalBusiness.Api {
	public partial class BeginLegacyClaimSendRequest {
		[JsonPropertyName("WithSignIn")]
		public bool? WithSignIn { get; set; }
	}

	public partial class BeginLegacyRequestRequest {
		[JsonPropertyName("CarrierNum")]
		public long? CarrierNum { get; set; }
		///<summary>Of a request without a claim: a claim has its clinic.</summary>
		[JsonPropertyName("ClinicNum")]
		public long? ClinicNum { get; set; }
		[JsonPropertyName("GroupNum")]
		public string? GroupNum { get; set; }
		[JsonPropertyName("Narrative")]
		public string? Narrative { get; set; }
		[JsonPropertyName("SubscriberID")]
		public string? SubscriberID { get; set; }
		[JsonPropertyName("WithSignIn")]
		public bool? WithSignIn { get; set; }
	}

	public partial class LegacyClaimSend {
		[JsonPropertyName("Connection")]
		public LegacyConnection? Connection { get; set; }
		[JsonPropertyName("SignIn")]
		public LegacySignIn? SignIn { get; set; }
	}

	public partial class LegacyRequest {
		[JsonPropertyName("Connection")]
		public LegacyConnection? Connection { get; set; }
		[JsonPropertyName("SignIn")]
		public LegacySignIn? SignIn { get; set; }
	}

	///<summary>The clearinghouse's settings that a connection needs, the clinic's own before the practice's.</summary>
	public partial class LegacyConnection {
		[JsonPropertyName("ClientProgram")]
		public string? ClientProgram { get; set; }
		[JsonPropertyName("CommBridge")]
		public string? CommBridge { get; set; }
		[JsonPropertyName("Description")]
		public string? Description { get; set; }
		[JsonPropertyName("Eformat")]
		public string? Eformat { get; set; }
		[JsonPropertyName("EnableXConnect")]
		public bool? EnableXConnect { get; set; }
		[JsonPropertyName("ExportPath")]
		public string? ExportPath { get; set; }
		[JsonPropertyName("ISA08")]
		public string? ISA08 { get; set; }
		[JsonPropertyName("ISA15")]
		public string? ISA15 { get; set; }
		[JsonPropertyName("IsAttachmentSendAllowed")]
		public bool? IsAttachmentSendAllowed { get; set; }
		[JsonPropertyName("IsClaimExportAllowed")]
		public bool? IsClaimExportAllowed { get; set; }
		[JsonPropertyName("IsEraDownloadAllowed")]
		public string? IsEraDownloadAllowed { get; set; }
		[JsonPropertyName("ResponsePath")]
		public string? ResponsePath { get; set; }
	}

	///<summary>What the clearinghouse asks of the practice. Never into a log, a file or a field that outlives the run.</summary>
	public partial class LegacySignIn {
		[JsonPropertyName("LocationID")]
		public string? LocationID { get; set; }
		[JsonPropertyName("LoginID")]
		public string? LoginID { get; set; }
		[JsonPropertyName("Partner")]
		public LegacySignInPartner? Partner { get; set; }
		[JsonPropertyName("Password")]
		public string? Password { get; set; }
	}

	///<summary>The practice's partner identity at DentalXChange.</summary>
	public partial class LegacySignInPartner {
		[JsonPropertyName("Client")]
		public string? Client { get; set; }
		[JsonPropertyName("ServiceID")]
		public string? ServiceID { get; set; }
	}
}
