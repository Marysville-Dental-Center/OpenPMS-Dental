// The program's side of the signer helper (UPDATE-SVC, docs/specs/update-service.md section 5.3): starts OpenPmsDentalReleaseSigner.exe elevated
// with a verb and a random pipe name, gives it the manifest over the pipe, and reads its one answer. Blocks while UAC asks and the helper works:
// never call it on the UI thread.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;

namespace OpenPmsDentalBusiness {
	///<summary>Starts a program that asks for elevation (UAC). The program passes ShellElevatedRunner; the tests a recorder.</summary>
	public interface IElevatedRunner {
		///<summary>Starts the program with the arguments. Null when the person declined the UAC prompt.</summary>
		Process? Start(string pathExe,IReadOnlyList<string> listArguments);
	}

	///<summary>ShellExecute: the program's manifest asks for requireAdministrator, so UAC asks (as for UpdateFileCopier).</summary>
	public class ShellElevatedRunner:IElevatedRunner {
		///<summary>ERROR_CANCELLED: the person declined UAC.</summary>
		private const int ERROR_CANCELLED=1223;

		public Process? Start(string pathExe,IReadOnlyList<string> listArguments) {
			ProcessStartInfo processStartInfo=new ProcessStartInfo();
			processStartInfo.FileName=pathExe;
			foreach(string argument in listArguments) {
				processStartInfo.ArgumentList.Add(argument);
			}
			processStartInfo.UseShellExecute=true;
			try {
				return Process.Start(processStartInfo);
			}
			catch(Win32Exception ex) when(ex.NativeErrorCode==ERROR_CANCELLED) {
				return null;
			}
		}
	}

	///<summary>What Create or Replace Release Key got from the helper.</summary>
	public class ReleaseKeyCreateResult {
		public bool IsCreated;
		public ReleaseKeyProvider Provider;
		public byte[] PublicKey=new byte[0];
		public string Reason="";
	}

	public class ReleaseSignerClient {
		private readonly string _pathSigner;
		private readonly IElevatedRunner _elevatedRunner;
		private readonly TimeSpan _timeSpanTimeout;

		///<param name="timeSpanTimeout">How long to wait for the helper to connect (UAC included) and answer.</param>
		public ReleaseSignerClient(string pathSigner,IElevatedRunner elevatedRunner,TimeSpan timeSpanTimeout) {
			_pathSigner=pathSigner;
			_elevatedRunner=elevatedRunner;
			_timeSpanTimeout=timeSpanTimeout;
		}

		///<summary>Has the helper sign the manifest's bytes with the key of the fingerprint (32 hex digits).</summary>
		public ReleaseSignResult Sign(byte[] arrayManifest,string shortFingerprint) {
			string answer;
			try {
				answer=Run(new List<string> { SignerProtocol.VERB_SIGN,"",shortFingerprint },arrayManifest);
			}
			catch(Exception ex) when(ex is IOException || ex is InvalidDataException || ex is TimeoutException || ex is OperationCanceledException
				|| ex is UnauthorizedAccessException || ex is Win32Exception)
			{
				return ReleaseSignResult.Failed(ex.Message);
			}
			string[] arrayParts=answer.Split(' ');
			if(arrayParts.Length==3 && arrayParts[0]=="ok") {
				try {
					return ReleaseSignResult.Signed(Convert.FromBase64String(arrayParts[1]),Convert.FromBase64String(arrayParts[2]));
				}
				catch(FormatException) {
					return ReleaseSignResult.Failed("the signer's answer is not readable");
				}
			}
			return ReleaseSignResult.Failed(DescribeRefusal(answer));
		}

		///<summary>Has the helper make the release key (isReplace: delete the old one and make a new one). With create, an existing key is
		///returned as it is.</summary>
		public ReleaseKeyCreateResult CreateKey(bool isReplace) {
			ReleaseKeyCreateResult releaseKeyCreateResult=new ReleaseKeyCreateResult();
			string answer;
			try {
				answer=Run(new List<string> { isReplace ? SignerProtocol.VERB_REPLACE : SignerProtocol.VERB_CREATE,"" },new byte[0]);
			}
			catch(Exception ex) when(ex is IOException || ex is InvalidDataException || ex is TimeoutException || ex is OperationCanceledException
				|| ex is UnauthorizedAccessException || ex is Win32Exception)
			{
				releaseKeyCreateResult.Reason=ex.Message;
				return releaseKeyCreateResult;
			}
			string[] arrayParts=answer.Split(' ');
			if(arrayParts.Length==3 && arrayParts[0]=="ok" && Enum.TryParse(arrayParts[1],ignoreCase:false,out ReleaseKeyProvider releaseKeyProvider)
				&& Enum.IsDefined(typeof(ReleaseKeyProvider),releaseKeyProvider))
			{
				try {
					releaseKeyCreateResult.PublicKey=Convert.FromBase64String(arrayParts[2]);
					using System.Security.Cryptography.ECDsa ecdsa=ReleaseSigning.ImportPublicKey(releaseKeyCreateResult.PublicKey);
					releaseKeyCreateResult.Provider=releaseKeyProvider;
					releaseKeyCreateResult.IsCreated=true;
					return releaseKeyCreateResult;
				}
				catch(Exception ex) when(ex is FormatException || ex is System.Security.Cryptography.CryptographicException) {
					releaseKeyCreateResult.Reason="the signer's answer is not readable";
					return releaseKeyCreateResult;
				}
			}
			releaseKeyCreateResult.Reason=DescribeRefusal(answer);
			return releaseKeyCreateResult;
		}

		///<summary>A refusal of the helper for people.</summary>
		public static string DescribeRefusal(string answer) {
			string code=answer.StartsWith("refused ",StringComparison.Ordinal) ? answer.Substring("refused ".Length) : "";
			switch(code) {
				case SignerProtocol.REFUSED_FILE_MISMATCH:
					return "the release's files are not the ones installed in the program folder";
				case SignerProtocol.REFUSED_NOT_UNDER_PROGRAM_FILES:
					return "the program is not installed under Program Files";
				case SignerProtocol.REFUSED_NO_KEY:
					return "this computer has no release key; create it again in Update Setup";
				case SignerProtocol.REFUSED_OTHER_KEY:
					return "the key on this computer is not the published release key; replace it in Update Setup";
				case SignerProtocol.REFUSED_UPDATER_PATH:
					return "the release names a file in the updater's folder";
				case SignerProtocol.REFUSED_CREATE_FAILED:
					return "the key could not be made in this computer's key store";
				case "":
					return "the signer's answer is not readable";
				default:
					return "the signer refused ("+code+")";
			}
		}

		///<summary>Starts the helper with the arguments (the second, empty, becomes the new pipe name), sends the request and returns the answer line.
		///Throws OperationCanceledException when UAC was declined, TimeoutException when the helper neither connects nor answers in time.</summary>
		private string Run(List<string> listArguments,byte[] arrayRequest) {
			string pipeName=SignerProtocol.NewPipeName();
			listArguments[1]=pipeName;
			using NamedPipeServerStream namedPipeServerStream=CreatePipe(pipeName);
			using Process? process=_elevatedRunner.Start(_pathSigner,listArguments);
			if(process==null) {
				throw new OperationCanceledException("the administrator's approval was declined");
			}
			using CancellationTokenSource cancellationTokenSource=new CancellationTokenSource(_timeSpanTimeout);
			System.Threading.Tasks.Task taskConnect=namedPipeServerStream.WaitForConnectionAsync(cancellationTokenSource.Token);
			while(!taskConnect.IsCompleted) {
				if(process.HasExited) {
					cancellationTokenSource.Cancel();
					throw new InvalidDataException("the signer ended without an answer");
				}
				if(cancellationTokenSource.IsCancellationRequested) {
					throw new TimeoutException("the signer did not answer in time");
				}
				Thread.Sleep(100);//A worker thread (see the class comment).
			}
			if(!taskConnect.IsCompletedSuccessfully) {
				throw new TimeoutException("the signer did not answer in time");
			}
			SignerProtocol.WriteRequest(namedPipeServerStream,arrayRequest);
			return SignerProtocol.ReadLine(namedPipeServerStream,SignerProtocol.MAX_ANSWER_CHARS);
		}

		///<summary>The pipe for one run: one instance, the current user and BUILTIN\Administrators only (an over-the-shoulder administrator's
		///elevated helper runs as another user).</summary>
		private static NamedPipeServerStream CreatePipe(string pipeName) {
			PipeSecurity pipeSecurity=new PipeSecurity();
			using WindowsIdentity windowsIdentity=WindowsIdentity.GetCurrent();
			if(windowsIdentity.User!=null) {
				pipeSecurity.AddAccessRule(new PipeAccessRule(windowsIdentity.User,PipeAccessRights.FullControl,AccessControlType.Allow));
			}
			pipeSecurity.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid,null),
				PipeAccessRights.FullControl,AccessControlType.Allow));
			return NamedPipeServerStreamAcl.Create(pipeName,PipeDirection.InOut,1,PipeTransmissionMode.Byte,
				PipeOptions.Asynchronous|PipeOptions.FirstPipeInstance,0,0,pipeSecurity);
		}
	}
}
