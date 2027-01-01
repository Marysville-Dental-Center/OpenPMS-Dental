// A document can have a note "_download_:" with the address of its file, which an interface left there instead of the file.
// The file is fetched from the practice's own server, or from this computer, and from nowhere else.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;
using System.Net.Http;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDentalBusiness {
	public static class NoteFileAddress {
		///<summary>The address when it may be asked, else null.</summary>
		public static Uri? GetAllowed(string address) {
			return GetAllowed(address,() => ApiConnection.GetAddress()!.Host);
		}

		///<summary>funcGetHostServer: the server of the practice's OpenPMS API, which is asked for only when the note has an address in the net.</summary>
		public static Uri? GetAllowed(string address,Func<string> funcGetHostServer) {
			if(!Uri.TryCreate(address.Trim(),UriKind.Absolute,out Uri? uri)) {
				return null;
			}
			if(uri.IsFile) {
				return uri.IsUnc || uri.LocalPath.StartsWith(@"\\",StringComparison.Ordinal) ? null : uri;
			}
			bool isWeb=uri.Scheme==Uri.UriSchemeHttps || uri.Scheme==Uri.UriSchemeHttp;
			return isWeb && uri.Host.Equals(funcGetHostServer(),StringComparison.OrdinalIgnoreCase) ? uri : null;
		}

		///<summary>Throws IOException, UnauthorizedAccessException or HttpRequestException, also for an answer that sends on to another address.</summary>
		public static void Fetch(Uri uri,string path) {
			if(uri.IsFile) {
				File.Copy(uri.LocalPath,path,overwrite:true);
				return;
			}
			using HttpClient httpClient=new HttpClient(new HttpClientHandler { AllowAutoRedirect=false });
			using HttpResponseMessage httpResponseMessage=httpClient.Send(new HttpRequestMessage(HttpMethod.Get,uri),HttpCompletionOption.ResponseHeadersRead);
			httpResponseMessage.EnsureSuccessStatusCode();
			using Stream stream=httpResponseMessage.Content.ReadAsStream();
			using FileStream fileStream=File.Create(path);
			stream.CopyTo(fileStream);
		}
	}
}
