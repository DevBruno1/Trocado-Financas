// Entrega ao navegador um arquivo que o Blazor já baixou da Api (com o token).
// Um <a href> direto para a Api não serviria: ele não leva o header Authorization.
window.trocadoDownload = async (fileName, contentType, streamRef) => {
    const buffer = await streamRef.arrayBuffer();
    const url = URL.createObjectURL(new Blob([buffer], { type: contentType }));
    const link = document.createElement("a");
    link.href = url;
    link.download = fileName;
    link.click();
    URL.revokeObjectURL(url); // libera a memória
};
