// SharpZipLib 1.4.x also has a type named ICSharpCode.SharpZipLib.Zip.ZipEncryptionMethod.
// Files that import both namespaces (ZipEditor.cs, ZipWriterHelper.cs) failed to compile with
// "ambiguous reference". This alias makes ZipEncryptionMethod mean ZIPMASTER's own enum everywhere
// in ZipMaster.Core.
global using ZipEncryptionMethod = ZipMaster.Core.Models.ZipEncryptionMethod;
