// The office's release key in the program (UPDATE-SVC, docs/specs/update-service.md sections 4, 5 and 8): its published public part, whether
// this computer signs a publish, the signing step of ForkReleases.Publish, the warnings around an unsigned publish, and what Help > Update and
// Update Setup show of the key and the signature.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Globalization;
using System.Text;

namespace OpenPmsDentalBusiness {
	///<summary>What the signer answered for one manifest.</summary>
	public class ReleaseSignResult {
		public bool IsSigned;
		public byte[] Signature=new byte[0];
		///<summary>The SubjectPublicKeyInfo of the key that signed.</summary>
		public byte[] PublicKey=new byte[0];
		///<summary>Why it did not sign, for the person publishing; "" when it signed.</summary>
		public string Reason="";

		public static ReleaseSignResult Signed(byte[] arraySignature,byte[] arrayPublicKey) {
			return new ReleaseSignResult { IsSigned=true,Signature=arraySignature,PublicKey=arrayPublicKey };
		}

		public static ReleaseSignResult Failed(string reason) {
			return new ReleaseSignResult { Reason=reason };
		}
	}

	///<summary>How ForkReleases.Publish signs (the program's seam; the tests pass a key made in memory).</summary>
	public class ReleasePublishSigner {
		///<summary>Signs the manifest's bytes with the key whose fingerprint (32 hex digits, ReleaseSigning.ShortFingerprint) is given: the program
		///starts the signer helper elevated (ReleaseSignerClient).</summary>
		public Func<byte[],string,ReleaseSignResult> FuncSign=(x,y) => ReleaseSignResult.Failed("No signer.");
		///<summary>Asked when this computer holds the key but signing failed: the question of ReleaseKeys.GetUnsignedQuestion, Yes to publish
		///unsigned. Null (a silent run) never publishes unsigned.</summary>
		public Func<string,bool>? FuncConfirmUnsigned;
		///<summary>True when the name is this computer's (the key row's Computer, ReleaseKeys.GetThisComputerName).</summary>
		public Func<string,bool> FuncIsThisComputer=x => string.Equals(x,ReleaseKeys.GetThisComputerName(),StringComparison.OrdinalIgnoreCase);
	}

	///<summary>Thrown by ForkReleases.Publish when this computer holds the release key, signing failed and nobody agreed to publish unsigned:
	///nothing was published.</summary>
	public class ReleaseSigningException:Exception {
		public ReleaseSigningException(string message):base(message) {
		}
	}

	///<summary>Whether a publish on this computer is signed (design section 5.5).</summary>
	public enum ReleaseSigningPlan {
		///<summary>No release key is published: unsigned, as before UPDATE-SVC.</summary>
		NoKey,
		///<summary>A key is published, but another computer holds it: unsigned, with a warning first.</summary>
		OtherComputer,
		///<summary>This computer holds the key: signed.</summary>
		ThisComputer,
	}

	///<summary>The published manifest's signature as Help > Update shows it (informational; the updater service decides for itself).</summary>
	public enum PublishedSignatureState {
		NothingPublished,
		NotSigned,
		SignedWithPublishedKey,
		SignedWithOtherKey,
		WrongSignature,
	}

	public static class ReleaseKeys {
		///<summary>The name of the computer the program runs on, as the key row's Computer and the manifest's PublishedBy record it: always
		///Environment.MachineName, the name the signing plan, the update server's role and IdIsThisComputer compare with. Never
		///ODEnvironment.MachineName, which in a Remote Desktop session is the client's name: a key made over Remote Desktop was recorded under the
		///client's name, so the computer holding it never signed (v0.4).</summary>
		public static string GetThisComputerName() {
			return Environment.MachineName;
		}

		///<summary>The published release key (ForkReleasePartType.ReleaseKey), or null when none is published or its row is not readable.</summary>
		public static ReleaseKeyRow? GetPublishedKeyRow() {
			ForkReleasePart? forkReleasePart=ForkReleaseParts.GetSingle(ForkReleasePartType.ReleaseKey);
			return ReleaseKeyRow.TryParse(ReleaseSigning.DecodeRow(forkReleasePart?.RawBase64));
		}

		public static ReleaseSigningPlan GetSigningPlan(ReleaseKeyRow? releaseKeyRow,Func<string,bool> funcIsThisComputer) {
			if(releaseKeyRow==null) {
				return ReleaseSigningPlan.NoKey;
			}
			return funcIsThisComputer(releaseKeyRow.Computer) ? ReleaseSigningPlan.ThisComputer : ReleaseSigningPlan.OtherComputer;
		}

		///<summary>The signing step of ForkReleases.Publish (design section 5.2): the signature row's RawBase64 to write with the program part, or ""
		///for an unsigned publish. Unsigned without asking when there is no signer (the tests, and tools that publish), no key, or another computer
		///holds it. On the key computer a failed signing asks releasePublishSigner.FuncConfirmUnsigned; with No, or no question (a silent run), it
		///throws ReleaseSigningException and nothing is published. A signature is kept only when it verifies with the published key.</summary>
		public static string SignForPublish(byte[] arrayManifest,ReleasePublishSigner? releasePublishSigner,out bool isSigned) {
			return SignForPublish(arrayManifest,releasePublishSigner,releasePublishSigner==null ? null : GetPublishedKeyRow(),out isSigned);
		}

		///<summary>UPDATE-API: the same with the published key as the caller read it.</summary>
		public static string SignForPublish(byte[] arrayManifest,ReleasePublishSigner? releasePublishSigner,ReleaseKeyRow? releaseKeyRow,out bool isSigned) {
			isSigned=false;
			if(releasePublishSigner==null) {
				return "";
			}
			if(IsUnsignedRefused && GetUnsignedRefusal(releaseKeyRow,releasePublishSigner.FuncIsThisComputer)!="") {
				throw new ReleaseSigningException(GetUnsignedRefusal(releaseKeyRow,releasePublishSigner.FuncIsThisComputer));
			}
			if(GetSigningPlan(releaseKeyRow,releasePublishSigner.FuncIsThisComputer)!=ReleaseSigningPlan.ThisComputer || releaseKeyRow==null) {
				return "";
			}
			string reason;
			ReleaseSignResult releaseSignResult=releasePublishSigner.FuncSign(arrayManifest,ReleaseSigning.ShortFingerprint(releaseKeyRow.Fingerprint));
			if(!releaseSignResult.IsSigned) {
				reason=releaseSignResult.Reason;
			}
			else if(ReleaseSigning.ComputeFingerprint(releaseSignResult.PublicKey)!=releaseKeyRow.Fingerprint) {
				reason="the key on this computer is not the published release key";
			}
			else if(!ReleaseSigning.VerifyManifest(releaseKeyRow.PublicKey,arrayManifest,releaseSignResult.Signature)) {
				reason="the signature does not verify";
			}
			else {
				isSigned=true;
				return ReleaseSigning.EncodeRow(ReleaseSignatureRow.Create(arrayManifest,releaseSignResult.Signature,releaseKeyRow.PublicKey).Serialize());
			}
			if(!IsUnsignedRefused && releasePublishSigner.FuncConfirmUnsigned!=null && releasePublishSigner.FuncConfirmUnsigned(GetUnsignedQuestion(reason))) {
				return "";
			}
			throw new ReleaseSigningException("The release could not be signed ("+reason+"), so it was not published. The other computers keep the "
				+"previous release.");
		}

		///<summary>The question when this computer holds the key and signing failed (design section 5.5). Its default answer is No.</summary>
		public static string GetUnsignedQuestion(string reason) {
			return "The release could not be signed ("+reason+"). Publish it without a signature? Every computer then needs an administrator to "
				+"install it.";
		}

		///<summary>UPDATE-API, section 5: while a release key is published, a release without its signature is not published, whoever asks for it: the computers would not install it, and the service refuses it.
		///So it is since version 1.0.</summary>
		public static bool IsUnsignedRefused {
			get { return SignedReleasesOnly.IsOn || Api.ReleasesThroughApi.IsOn; }
		}

		///<summary>UPDATE-API, section 5: once only signed releases are installed, a computer that does not hold the published key publishes nothing: why, and what to do; "" where it may.</summary>
		public static string GetUnsignedRefusal(ReleaseKeyRow? releaseKeyRow,Func<string,bool> funcIsThisComputer) {
			if(GetSigningPlan(releaseKeyRow,funcIsThisComputer)!=ReleaseSigningPlan.OtherComputer || releaseKeyRow==null) {
				return "";
			}
			return "This computer does not hold the practice's release key ("+ReleaseSigning.FormatFingerprint(releaseKeyRow.Fingerprint)+", on "+releaseKeyRow.Computer
				+"), so it can't sign the release, and the other computers would not install it. It was not published.\r\n\r\nPublish it on "+releaseKeyRow.Computer
				+". If that computer or its key is gone, replace the key in Update Setup on the update server; an administrator then confirms the new key once on each computer.";
		}

		///<summary>The warning the publish question gets on a computer that does not hold the published key (design section 5.5), "" elsewhere.
		///</summary>
		public static string GetUnsignedWarning(ReleaseKeyRow? releaseKeyRow,Func<string,bool> funcIsThisComputer) {
			if(GetSigningPlan(releaseKeyRow,funcIsThisComputer)!=ReleaseSigningPlan.OtherComputer || releaseKeyRow==null) {
				return "";
			}
			return "This computer does not hold the office's release key ("+ReleaseSigning.FormatFingerprint(releaseKeyRow.Fingerprint)+", on "
				+releaseKeyRow.Computer+"), so this release will not be signed and every computer needs an administrator to install it. To sign it, "
				+"publish on the computer that holds the key, or, on the named update server, replace the key in Update Setup.";
		}

		///<summary>The line the startup publish question gets while a key exists (design section 5.5), "" without one.</summary>
		public static string GetAttestationReminder(ReleaseKeyRow? releaseKeyRow) {
			if(releaseKeyRow==null) {
				return "";
			}
			return "Sign and publish only a setup you checked with gh attestation verify (Installing, Updates).";
		}

		///<summary>The published manifest's signature against the published key (Help > Update's Published row).</summary>
		public static PublishedSignatureState GetPublishedSignatureState(byte[]? arrayManifest,string? signatureRowText,ReleaseKeyRow? releaseKeyRow) {
			if(arrayManifest==null) {
				return PublishedSignatureState.NothingPublished;
			}
			ReleaseSignatureRow? releaseSignatureRow=ReleaseSignatureRow.TryParse(signatureRowText);
			if(releaseSignatureRow==null || releaseSignatureRow.ManifestSha256!=ReleaseManifest.ComputeSha256(arrayManifest)) {
				return PublishedSignatureState.NotSigned;
			}
			if(releaseKeyRow==null || releaseSignatureRow.KeyFingerprint!=releaseKeyRow.Fingerprint) {
				return PublishedSignatureState.SignedWithOtherKey;
			}
			switch(ReleaseSigning.Check(releaseKeyRow.PublicKey,arrayManifest,signatureRowText)) {
				case ReleaseSignatureCheck.Ok:
					return PublishedSignatureState.SignedWithPublishedKey;
				default:
					return PublishedSignatureState.WrongSignature;
			}
		}

		///<summary>Reads the published manifest's bytes, its signature row and the key row and gives the state.</summary>
		public static PublishedSignatureState ReadPublishedSignatureState(ReleaseKeyRow? releaseKeyRow) {
			ForkReleasePart? forkReleasePartManifest=ForkReleaseParts.GetManifest(isRuntime:false);
			byte[]? arrayManifest=null;
			if(forkReleasePartManifest!=null) {
				try {
					arrayManifest=Convert.FromBase64String(forkReleasePartManifest.RawBase64??"");
				}
				catch(FormatException) {
					arrayManifest=new byte[0];
				}
			}
			string? signatureRowText=ReleaseSigning.DecodeRow(ForkReleaseParts.GetSingle(ForkReleasePartType.ProgramManifestSignature)?.RawBase64);
			return GetPublishedSignatureState(arrayManifest,signatureRowText,releaseKeyRow);
		}

		///<summary>What the Published row of Help > Update adds about the signature (design section 8.1).</summary>
		public static string DescribeSignatureState(PublishedSignatureState publishedSignatureState,ReleaseKeyRow? releaseKeyRow) {
			switch(publishedSignatureState) {
				case PublishedSignatureState.SignedWithPublishedKey:
					return "signed with the office's release key "+ShortGroups(releaseKeyRow?.Fingerprint);
				case PublishedSignatureState.SignedWithOtherKey:
					return "signed with another key";
				case PublishedSignatureState.WrongSignature:
					return "its signature does not match it";
				case PublishedSignatureState.NotSigned:
					return "not signed";
				default:
					return "";
			}
		}

		///<summary>"3F2A 91C0 ..." (the first two groups) for a short mention; "" for none.</summary>
		public static string ShortGroups(string? fingerprint) {
			string formatted=ReleaseSigning.FormatFingerprint(fingerprint??"");
			return formatted.Length<9 ? "" : formatted.Substring(0,9)+" ...";
		}

		///<summary>True when the key's computer is the named update server (design section 4.1), by the rule the role uses (GetUpdateServerRole,
		///ODEnvironment.IdIsThisComputer): the same name, case ignored; or the key is on this computer and the preference names this computer, by
		///its name or one of its addresses; or funcIsSameComputer finds that the two names are one computer (the program resolves them, for a
		///computer that is neither). A blank preference names no server, so there is nothing to differ from.</summary>
		public static bool IsKeyOnUpdateServer(ReleaseKeyRow releaseKeyRow,string updateServerName,Func<string,bool> funcIsThisComputer,
			Func<string,string,bool>? funcIsSameComputer)
		{
			string serverName=updateServerName.Trim();
			if(serverName=="" || string.Equals(releaseKeyRow.Computer,serverName,StringComparison.OrdinalIgnoreCase)) {
				return true;
			}
			if(funcIsThisComputer(releaseKeyRow.Computer) && funcIsThisComputer(serverName)) {
				return true;
			}
			return funcIsSameComputer!=null && funcIsSameComputer(releaseKeyRow.Computer,serverName);
		}

		///<summary>True when the two names resolve to a shared address (Update Setup's funcIsSameComputer). A name that does not resolve is not
		///the same computer.</summary>
		public static bool ResolveToSameComputer(string name1,string name2) {
			try {
				System.Net.IPAddress[] arrayAddresses1=System.Net.Dns.GetHostAddresses(name1.Trim());
				System.Net.IPAddress[] arrayAddresses2=System.Net.Dns.GetHostAddresses(name2.Trim());
				foreach(System.Net.IPAddress ipAddress in arrayAddresses1) {
					if(!System.Net.IPAddress.IsLoopback(ipAddress) && Array.IndexOf(arrayAddresses2,ipAddress)>=0) {
						return true;
					}
				}
			}
			catch(System.Net.Sockets.SocketException) {
				return false;
			}
			catch(ArgumentException) {
				return false;
			}
			return false;
		}

		///<summary>Update Setup's Release key row (design section 4.1): the fingerprint, where the key is and when it was made, or why there is
		///none; and a warning when the key's computer is not the named update server (IsKeyOnUpdateServer).</summary>
		public static string DescribeKeyForSetup(ReleaseKeyRow? releaseKeyRow,string updateServerName,Func<string,bool> funcIsThisComputer,
			Func<string,string,bool>? funcIsSameComputer)
		{
			if(releaseKeyRow==null) {
				return "None: every computer needs an administrator for each update";
			}
			string where=releaseKeyRow.Provider==ReleaseKeyProvider.Platform ? "in the TPM of "+releaseKeyRow.Computer : "on "+releaseKeyRow.Computer;
			string text=ReleaseSigning.FormatFingerprint(releaseKeyRow.Fingerprint)+" ("+where+", created "
				+releaseKeyRow.CreatedUtc.ToLocalTime().ToString("d",CultureInfo.CurrentCulture)+")";
			if(!IsKeyOnUpdateServer(releaseKeyRow,updateServerName,funcIsThisComputer,funcIsSameComputer)) {
				text=ReleaseSigning.FormatFingerprint(releaseKeyRow.Fingerprint)+" (on "+releaseKeyRow.Computer+", which is not the update server: "
					+"releases it publishes are not signed until a key is created on "+updateServerName.Trim()+")";
			}
			return text;
		}

		///<summary>Update Setup's Update server row (design section 4.1): the name, read-only, and where it is set.</summary>
		public static string DescribeUpdateServerForSetup(string updateServerName) {
			if(string.IsNullOrWhiteSpace(updateServerName)) {
				return "Not named (set it in Setup > Preferences > Main Window - General > Miscellaneous)";
			}
			return updateServerName.Trim()+" (set in Setup > Preferences > Main Window - General > Miscellaneous)";
		}

		///<summary>The line beside Create Release Key: why it is disabled, or what the key does.</summary>
		public static string GetCreateKeyNote(string updateServerName,Func<string,bool> funcIsThisComputer) {
			string refusal=GetCreateKeyRefusal(updateServerName,funcIsThisComputer);
			if(refusal!="") {
				return refusal;
			}
			return "Releases this computer publishes are signed with it; the other computers then update without an administrator.";
		}

		///<summary>What Create or Replace Release Key says when the key was made (design section 4.1).</summary>
		public static string GetKeyCreatedMessage(ReleaseKeyRow releaseKeyRow,bool isReplace) {
			string where=releaseKeyRow.Provider==ReleaseKeyProvider.Platform ? "in this computer's TPM" : "in this computer's key store";
			return (isReplace ? "Release key replaced " : "Release key created ")+where+". Fingerprint: "+ReleaseSigning.FormatFingerprint(releaseKeyRow.Fingerprint)
				+". Keep a note of it: each computer shows it once, for an administrator to compare.";
		}

		///<summary>The question before Replace Release Key (design section 4.5). Its default answer is No.</summary>
		public static string GetReplaceQuestion() {
			return "Replace the release key? The old key is deleted, and each computer needs an administrator once to trust the new one.";
		}

		///<summary>Why Create Release Key is disabled in Update Setup, or "" when this computer may make the key: only the named update server.
		///</summary>
		public static string GetCreateKeyRefusal(string updateServerName,Func<string,bool> funcIsThisComputer) {
			if(string.IsNullOrWhiteSpace(updateServerName)) {
				return "Name the update server first (Setup > Preferences > Main Window - General > Miscellaneous, Update Server); only that computer "
					+"holds the release key.";
			}
			if(!funcIsThisComputer(updateServerName.Trim())) {
				return "Create it on the update server, "+updateServerName.Trim()+".";
			}
			return "";
		}

		///<summary>Publishes the public part of a key the signer made (Create or Replace Release Key) and writes the security log entry. Returns the
		///row written.</summary>
		public static ReleaseKeyRow PublishKey(byte[] arrayPublicKey,ReleaseKeyProvider releaseKeyProvider,string computerName,DateTime dateTimeUtc,
			long userNum,string compNameForLog,bool isReplace)
		{
			ReleaseKeyRow releaseKeyRow=ReleaseKeyRow.Create(arrayPublicKey,releaseKeyProvider,computerName,dateTimeUtc);
			if(Api.ReleasesThroughApi.IsOn) {
				Api.ReleasesThroughApi.ReplaceReleaseKey(releaseKeyRow);//the service writes the audit trail
				return releaseKeyRow;
			}
			ForkReleaseParts.ReplaceReleaseKey(ReleaseSigning.EncodeRow(releaseKeyRow.Serialize()));
			SecurityLog securityLog=new SecurityLog();
			securityLog.PermType=EnumPermType.UpdateInstall;
			securityLog.UserNum=userNum;
			securityLog.LogDateTime=DateTime.Now;
			securityLog.LogText=(isReplace ? "Release key replaced" : "Release key created")+" on "+releaseKeyRow.Computer+" ("+releaseKeyRow.Provider
				+"). Fingerprint "+ReleaseSigning.FormatFingerprint(releaseKeyRow.Fingerprint)+".";
			securityLog.CompName=compNameForLog;
			SecurityLogs.MakeLogEntry(securityLog);
			return releaseKeyRow;
		}

		///<summary>The security log entry of a refusal for a signature reason (design section 6.7), so the office sees an unsigned or wrongly signed
		///publish.</summary>
		public static void LogSignatureRefusal(ReleaseManifest releaseManifest,string code,long userNum,string compNameForLog,bool isFinal=false) {
			if(Api.ReleasesThroughApi.IsOn) {
				Api.ReleasesThroughApi.LogRefusal(releaseManifest.BuildId,code,compNameForLog);
				return;
			}
			string releaseText=releaseManifest.ReleaseVersion+" (build "+releaseManifest.BuildId.Substring(0,Math.Min(12,releaseManifest.BuildId.Length))+")";
			SecurityLog securityLog=new SecurityLog();
			securityLog.PermType=EnumPermType.UpdateInstall;
			securityLog.UserNum=userNum;
			securityLog.LogDateTime=DateTime.Now;
			securityLog.LogText="The updater refused release "+releaseText+": "+code+(isFinal ? ". It was not installed." : ". The update was offered with an administrator instead.");
			securityLog.CompName=compNameForLog;
			SecurityLogs.MakeLogEntry(securityLog);
		}
	}
}
