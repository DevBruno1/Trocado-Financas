namespace Trocado.Web.Handlers;

public record FileDownload(byte[] Content, string FileName, string ContentType);
