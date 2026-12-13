// Open PMS - Dental: the parts of the .NET Framework's System.Web that the Direct Project's Health.Direct.Common 1.2.0.8 uses and .NET 10
// does not have, so its source builds unchanged (third-party\build\DirectProject.props; docs\develop\third-party-source-builds.md).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
//
// Used by upstream's Caching\CachingBase.cs and Caching\Cache.cs (HttpRuntime.Cache, the ASP.NET cache, which the .NET Framework also gives a
// program outside ASP.NET) and Diagnostics\LogFileSection.cs (HostingEnvironment.ApplicationPhysicalPath, null outside ASP.NET). The program
// uses neither: its resolvers run without a cache (EmailMessages: DnsCertResolver without cacheEnabled, LdapCertResolver), and it reads no
// Direct log settings. Until CODESIGN-0 the prebuilt .NET Framework file referenced System.Web's types, which .NET 10 does not have, so these
// code paths could not load; here they work as on the .NET Framework outside ASP.NET: an in-memory cache with absolute expiry, and no
// application path. Only the members upstream calls exist; the types upstream's public and protected members name (CacheItemPriority,
// CacheItemRemovedReason) are public, the rest internal. C# 7.3, as upstream's code here (no nullable annotations).
using System;
using System.Collections.Generic;

namespace System.Web.Caching {
	///<summary>The ASP.NET cache's item priorities, with the .NET Framework's values. This cache keeps every item until it expires or is
	///removed, whatever its priority (the .NET Framework's trims low-priority items under memory pressure).</summary>
	public enum CacheItemPriority {
		Low=1,
		BelowNormal=2,
		Normal=3,
		Default=3,
		AboveNormal=4,
		High=5,
		NotRemovable=6,
	}

	///<summary>Why an item left the cache, with the .NET Framework's values.</summary>
	public enum CacheItemRemovedReason {
		Removed=1,
		Expired=2,
		Underused=3,
		DependencyChanged=4,
	}

	///<summary>Called when an item leaves the cache.</summary>
	internal delegate void CacheItemRemovedCallback(string key,object value,CacheItemRemovedReason reason);

	///<summary>A cache dependency; upstream passes none (null).</summary>
	internal sealed class CacheDependency {
	}

	///<summary>The process-wide in-memory cache HttpRuntime.Cache returns: absolute expiry, checked when an item is read, inserted or removed;
	///thread-safe. The removal callback runs outside the lock, with Removed when an item is replaced or removed and Expired when an expired
	///item is found.</summary>
	internal sealed class Cache {
		public static readonly DateTime NoAbsoluteExpiration=DateTime.MaxValue;
		public static readonly TimeSpan NoSlidingExpiration=TimeSpan.Zero;

		private readonly object _lock=new object();
		private readonly Dictionary<string,Entry> _dictEntries=new Dictionary<string,Entry>(StringComparer.Ordinal);

		private sealed class Entry {
			public object Value;
			public DateTime DateTimeExpiresUtc;
			public CacheItemRemovedCallback Callback;
		}

		public object this[string key] {
			get {
				if(key==null) {
					throw new ArgumentNullException(nameof(key));
				}
				Entry entryExpired=null;
				object value=null;
				lock(_lock) {
					if(_dictEntries.TryGetValue(key,out Entry entry)) {
						if(IsExpired(entry)) {
							_dictEntries.Remove(key);
							entryExpired=entry;
						}
						else {
							value=entry.Value;
						}
					}
				}
				Notify(key,entryExpired,CacheItemRemovedReason.Expired);
				return value;
			}
		}

		public void Insert(string key,object value,CacheDependency dependencies,DateTime absoluteExpiration,TimeSpan slidingExpiration,
			CacheItemPriority priority,CacheItemRemovedCallback onRemoveCallback)
		{
			if(key==null) {
				throw new ArgumentNullException(nameof(key));
			}
			if(value==null) {
				throw new ArgumentNullException(nameof(value));
			}
			if(slidingExpiration!=NoSlidingExpiration) {
				throw new NotSupportedException("Sliding expiration is not supported.");
			}
			Entry entryOld;
			lock(_lock) {
				_dictEntries.TryGetValue(key,out entryOld);
				Entry entryNew=new Entry();
				entryNew.Value=value;
				entryNew.DateTimeExpiresUtc=absoluteExpiration==NoAbsoluteExpiration ? DateTime.MaxValue : absoluteExpiration.ToUniversalTime();
				entryNew.Callback=onRemoveCallback;
				_dictEntries[key]=entryNew;
			}
			Notify(key,entryOld,CacheItemRemovedReason.Removed);
		}

		public object Remove(string key) {
			if(key==null) {
				throw new ArgumentNullException(nameof(key));
			}
			Entry entry;
			lock(_lock) {
				if(!_dictEntries.TryGetValue(key,out entry)) {
					return null;
				}
				_dictEntries.Remove(key);
			}
			bool isExpired=IsExpired(entry);
			Notify(key,entry,isExpired ? CacheItemRemovedReason.Expired : CacheItemRemovedReason.Removed);
			return isExpired ? null : entry.Value;
		}

		private static bool IsExpired(Entry entry) {
			return entry.DateTimeExpiresUtc!=DateTime.MaxValue && DateTime.UtcNow>=entry.DateTimeExpiresUtc;
		}

		private static void Notify(string key,Entry entry,CacheItemRemovedReason reason) {
			if(entry!=null && entry.Callback!=null) {
				entry.Callback(key,entry.Value,reason);
			}
		}
	}
}

namespace System.Web {
	///<summary>HttpRuntime.Cache: one cache for the process, as the .NET Framework's.</summary>
	internal static class HttpRuntime {
		public static readonly Caching.Cache Cache=new Caching.Cache();
	}
}

namespace System.Web.Hosting {
	///<summary>Outside ASP.NET the .NET Framework gives no application path (null), and upstream then uses the current folder.</summary>
	internal static class HostingEnvironment {
		public static string ApplicationPhysicalPath {
			get { return null; }
		}
	}
}
