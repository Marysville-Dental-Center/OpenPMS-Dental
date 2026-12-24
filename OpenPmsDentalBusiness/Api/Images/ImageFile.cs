// MA-ROUTE-IMAGES (docs/specs/api-images-forms.md, 4.1): a file on its way into a patient's images: its length and fingerprint, and its bytes read from the start for each
// try, so that a large file, a video, is never whole in memory.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;
using System.Security.Cryptography;

namespace OpenPmsDentalBusiness.Api.ImagesArea {
	public sealed class ImageFile {
		private readonly Func<Stream> _funcOpen;
		public long Length { get; }
		///<summary>As the API compares it: SHA-256 in small hexadecimal digits.</summary>
		public string Sha256 { get; }

		private ImageFile(Func<Stream> funcOpen) {
			_funcOpen=funcOpen;
			using Stream stream=funcOpen();
			Length=stream.Length;
			Sha256=Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
		}

		///<summary>The caller leaves the bytes as they are.</summary>
		public static ImageFile Of(byte[] arrayBytes) {
			return new ImageFile(() => new MemoryStream(arrayBytes,writable:false));
		}

		///<summary>Throws as opening a file does. A file that changes while it is sent is refused by the API, whose fingerprint then differs.</summary>
		public static ImageFile Of(string path) {
			return new ImageFile(() => new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,81920,FileOptions.SequentialScan));
		}

		///<summary>The file from its start; who opens it disposes it.</summary>
		public Stream Open() {
			return _funcOpen();
		}
	}
}
