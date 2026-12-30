// The file of an attachment could not be stored (docs/port-notes/READS-SETUP.md, section 14). Whoever receives e-mail goes by it: a message is received with its attachments or not at all.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using CodeBase;

namespace OpenPmsDentalBusiness {
	public class AttachStoreException:ODException {
		///<summary>This computer doesn't reach the practice's folder now, so no other file can be stored either. False: it was this one file.</summary>
		public bool IsFolderMissing { get; }

		public AttachStoreException(string message,bool isFolderMissing,Exception? inner=null) : base(message,inner) {
			IsFolderMissing=isFolderMissing;
		}
	}
}
