// The signer helper: OpenPmsDentalReleaseSigner.exe, in the program folder, started elevated by the program (UPDATE-SVC,
// docs/specs/update-service.md section 5.3).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using OpenPmsDentalBusiness;

namespace OpenPmsDentalReleaseSigner {
	///<summary>Its command line is a verb (create, replace or sign), the program's pipe name, and for sign the key's fingerprint; no paths. It
	///connects to the pipe, reads one request, writes one answer and ends. Exit code 0 when it answered, 2 for a bad command line, 3 when the pipe
	///failed.</summary>
	internal static class Program {
		private const int CONNECT_TIMEOUT_MS=30000;

		[STAThread]
		private static int Main(string[] arrayArgs) {
			string? refusal=SignerProtocol.CheckArguments(arrayArgs);
			if(refusal!=null) {
				Log("refused "+refusal+" (command line)");
				return 2;
			}
			string verb=arrayArgs[0];
			string pipeName=arrayArgs[1];
			string shortFingerprint=arrayArgs.Length>2 ? arrayArgs[2] : "";
			string folderProgram=AppContext.BaseDirectory;
			string folderProgramFiles=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
			SignerRunner signerRunner=new SignerRunner(new CngReleaseKeyStore(),folderProgram,folderProgramFiles,Log);
			try {
				using NamedPipeClientStream namedPipeClientStream=new NamedPipeClientStream(".",pipeName,PipeDirection.InOut);
				namedPipeClientStream.Connect(CONNECT_TIMEOUT_MS);
				byte[] arrayRequest=SignerProtocol.ReadRequest(namedPipeClientStream);
				SignerProtocol.WriteLine(namedPipeClientStream,signerRunner.Handle(verb,shortFingerprint,arrayRequest));
				return 0;
			}
			catch(Exception ex) when(ex is IOException || ex is TimeoutException || ex is UnauthorizedAccessException || ex is InvalidDataException) {
				Log(verb+": the pipe failed: "+ex.GetType().Name);
				return 3;
			}
		}

		///<summary>One line in %ProgramData%\OpenPMS-Dental\Logger\ReleaseSigner\signer.log: the verb, the release and build, the fingerprint, the
		///outcome. Never a path or value from outside but those.</summary>
		private static void Log(string text) {
			try {
				string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),"OpenPMS-Dental","Logger","ReleaseSigner");
				Directory.CreateDirectory(folder);
				File.AppendAllText(Path.Combine(folder,"signer.log"),DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'",CultureInfo.InvariantCulture)+" "
					+text+Environment.NewLine);
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				//No log: the answer still goes to the program, which logs the outcome too.
			}
		}
	}
}
