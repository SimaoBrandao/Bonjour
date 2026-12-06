/*
 * Bonjour — liga uma página web ao scanner do PC.
 *
 *   var bonjour = new Bonjour();
 *
 * O Bonjour só aceita o site gravado em Configuração.
 * O browser indica esse endereço. Esta biblioteca não envia senha.
 *
 *   var scanners = await bonjour.scanners();
 *   // { id, name, driver: "twain" | "wia", hasTwain, hasWia }
 *
 *   var digitalizacao = await bonjour.scan();
 *   formulario.append("anexo", digitalizacao.file);
 *
 *   var codigos = await bonjour.scanQr();
 *
 *   await bonjour.attachToInput(document.querySelector("#anexo"));
 *   await bonjour.upload("/api/documentos", { field: "anexo" });
 *
 * driver "twain" = equipamento com driver TWAIN.
 * driver "wia"   = impressora/scanner normal do Windows.
 * Sem driver no pedido, o Bonjour escolhe sozinho.
 */
(function (window) {

    "use strict";

    class Bonjour {

        constructor(opcoes) {

            opcoes = opcoes || {};

            this.baseUrl = String(opcoes.baseUrl || "http://127.0.0.1:1975").replace(/\/+$/, "");
            this.token = opcoes.token ? String(opcoes.token).trim() : "";
            this.tentativas = opcoes.tentativas || 10;
            this.intervalo = opcoes.intervalo || 1000;
        }

        async isAvailable() {

            try {

                const resposta = await this._request("/status", { method: "GET" });
                return !!(resposta && resposta.success === true);

            } catch (erro) {

                if (erro && erro.offline) {
                    return false;
                }

                throw erro;
            }
        }

        async status() {

            return await this._request("/status", { method: "GET" });
        }

        async scanners() {

            const resposta = await this._request("/scanners", { method: "GET" });
            const lista = resposta && resposta.scanners ? resposta.scanners : [];

            return lista.map(function (item) {

                item = item || {};

                return {
                    id: item.id || item.Id || "",
                    name: item.name || item.Name || "",
                    driver: String(item.driver || item.Driver || "").toLowerCase(),
                    hasTwain: item.hasTwain === true || item.HasTwain === true,
                    hasWia: item.hasWia === true || item.HasWia === true,
                    feeder: item.feeder === true || item.Feeder === true,
                    flatbed: item.flatbed !== false && item.Flatbed !== false,
                    duplex: item.duplex === true || item.Duplex === true
                };
            });
        }

        async scan(opcoes) {

            let resposta;

            try {

                resposta = await fetch(this.baseUrl + "/scan", {
                    method: "POST",
                    headers: this._cabecalhos({
                        "Content-Type": "application/json"
                    }),
                    body: JSON.stringify(this._pedido(opcoes))
                });

            } catch (erro) {

                throw this._semLigacao();
            }

            if (!resposta.ok) {

                let dados = null;

                try {
                    dados = await resposta.json();
                } catch (erroJson) {
                }

                throw new Error(
                    dados && dados.error ? dados.error : "Erro HTTP " + resposta.status
                );
            }

            const mime = (resposta.headers.get("Content-Type") || "application/pdf").split(";")[0].trim();
            const blob = await resposta.blob();
            const nome = this._nomeDoFicheiro(resposta, mime);
            const ficheiro = new File([blob], nome, {
                type: mime || "application/pdf",
                lastModified: Date.now()
            });

            return {
                file: ficheiro,
                blob: blob,
                fileName: nome,
                mimeType: ficheiro.type,
                driver: resposta.headers.get("X-Bonjour-Driver") || "",
                scanner: resposta.headers.get("X-Bonjour-Scanner") || "",
                source: resposta.headers.get("X-Bonjour-Source") || "",
                format: resposta.headers.get("X-Bonjour-Format") || ""
            };
        }

        async scanQr(opcoes) {

            const resposta = await this._request("/qr", {
                method: "POST",
                body: JSON.stringify(this._pedido(opcoes))
            });
            const lista = resposta && resposta.qr ? resposta.qr : [];

            return lista.map(function (item) {
                return item == null ? "" : String(item);
            }).filter(function (item) {
                return item.length > 0;
            });
        }

        async download(opcoes) {

            const resultado = await this.scan(opcoes);
            const url = URL.createObjectURL(resultado.blob);
            const link = document.createElement("a");

            link.href = url;
            link.download = resultado.fileName;
            document.body.appendChild(link);
            link.click();
            link.remove();

            setTimeout(function () {
                URL.revokeObjectURL(url);
            }, 1000);

            return resultado;
        }

        async scanToFormData(formData, nomeCampo, opcoes) {

            if (!formData || typeof formData.append !== "function") {
                throw new Error("Indique o FormData onde o documento será anexado.");
            }

            nomeCampo = nomeCampo || "file";
            const resultado = await this.scan(opcoes);
            formData.append(nomeCampo, resultado.file, resultado.fileName);
            return resultado;
        }

        async attachToInput(input, opcoes) {

            if (!input) {
                throw new Error("Indique o campo de ficheiro onde o documento será anexado.");
            }

            if (input.type && input.type !== "file") {
                throw new Error("O campo indicado não aceita ficheiros.");
            }

            const resultado = await this.scan(opcoes);
            const transferencia = new DataTransfer();
            transferencia.items.add(resultado.file);

            const descritor = Object.getOwnPropertyDescriptor(window.HTMLInputElement.prototype, "files");

            if (descritor && descritor.set) {
                descritor.set.call(input, transferencia.files);
            } else {
                input.files = transferencia.files;
            }

            input.dispatchEvent(new Event("input", { bubbles: true }));
            input.dispatchEvent(new Event("change", { bubbles: true }));
            return resultado;
        }

        async upload(url, opcoes) {

            if (!url) {
                throw new Error("Indique o endereço de upload.");
            }

            opcoes = opcoes || {};

            const dados = opcoes.formData instanceof FormData ? opcoes.formData : new FormData();

            if (opcoes.fields) {

                Object.keys(opcoes.fields).forEach(function (chave) {
                    dados.append(chave, opcoes.fields[chave]);
                });
            }

            const resultado = await this.scanToFormData(
                dados,
                opcoes.field || "file",
                opcoes.scan || opcoes
            );
            const resposta = await fetch(url, {
                method: "POST",
                body: dados,
                credentials: opcoes.credentials || "include"
            });

            if (!resposta.ok) {
                const erroUpload = new Error("O upload falhou (HTTP " + resposta.status + ").");
                erroUpload.file = resultado.file;
                erroUpload.scan = resultado;
                erroUpload.response = resposta;
                throw erroUpload;
            }

            resultado.response = resposta;
            return resultado;
        }

        async cancel() {

            return await this._request("/cancel", { method: "POST" });
        }

        async waitUntilReady() {

            const disponivel = await this._aguardarDisponibilidade();

            if (!disponivel) {
                throw new Error(
                    "Não foi possível conectar ao Bonjour. Verifique se o Bonjour está em execução."
                );
            }

            return true;
        }

        async _aguardarDisponibilidade() {

            for (let tentativa = 1; tentativa <= this.tentativas; tentativa++) {

                if (await this.isAvailable()) {
                    return true;
                }

                if (tentativa < this.tentativas) {

                    await new Promise(function (resolver) {
                        setTimeout(resolver, this.intervalo);
                    }.bind(this));
                }
            }

            return false;
        }

        _pedido(opcoes) {

            const pedido = {};

            if (!opcoes) {
                return pedido;
            }

            if (opcoes.scanner) {
                pedido.scanner = opcoes.scanner;
            }

            if (opcoes.scannerName) {
                pedido.scannerName = opcoes.scannerName;
            }

            if (opcoes.driver) {
                pedido.driver = opcoes.driver;
            }

            if (opcoes.source) {
                pedido.source = opcoes.source;
            }

            if (opcoes.dpi !== undefined && opcoes.dpi !== null && opcoes.dpi !== "") {
                const dpi = Number(opcoes.dpi);

                if (Number.isFinite(dpi) && dpi > 0) {
                    pedido.dpi = Math.round(dpi);
                }
            }

            const cor = this._booleano(opcoes.color);
            const frenteVerso = this._booleano(opcoes.duplex);

            if (cor !== null) {
                pedido.color = cor;
            }

            if (frenteVerso !== null) {
                pedido.duplex = frenteVerso;
            }

            if (opcoes.format) {
                pedido.format = opcoes.format;
            }

            return pedido;
        }

        _cabecalhos(extra) {

            const cabecalhos = Object.assign({}, extra || {});

            if (this.token) {
                cabecalhos.Authorization = this.token;
            }

            return cabecalhos;
        }

        _booleano(valor) {

            if (typeof valor === "boolean") {
                return valor;
            }

            if (valor === "true" || valor === "1" || valor === 1) {
                return true;
            }

            if (valor === "false" || valor === "0" || valor === 0) {
                return false;
            }

            return null;
        }

        _nomeDoFicheiro(resposta, mime) {

            const disposicao = resposta.headers.get("Content-Disposition");

            if (disposicao) {

                const resultado = /filename="([^"]+)"/i.exec(disposicao);

                if (resultado && resultado[1]) {
                    return resultado[1];
                }
            }

            if (mime.indexOf("png") >= 0) {
                return "documento_digitalizado.png";
            }

            if (mime.indexOf("jpeg") >= 0 || mime.indexOf("jpg") >= 0) {
                return "documento_digitalizado.jpg";
            }

            return "documento_digitalizado.pdf";
        }

        async _request(endpoint, opcoes) {

            opcoes = opcoes || {};

            const cabecalhos = this._cabecalhos(opcoes.headers);

            if (opcoes.body) {
                cabecalhos["Content-Type"] = "application/json";
            }

            opcoes.headers = cabecalhos;

            let resposta;

            try {
                resposta = await fetch(this.baseUrl + endpoint, opcoes);
            } catch (erro) {
                throw this._semLigacao();
            }

            const texto = await resposta.text();
            let dados;

            try {
                dados = texto ? JSON.parse(texto) : null;
            } catch (erro) {
                throw new Error("O Bonjour devolveu uma resposta inválida.");
            }

            if (!resposta.ok) {
                throw new Error(
                    dados && dados.error ? dados.error : "Erro HTTP " + resposta.status
                );
            }

            return dados;
        }

        _semLigacao() {

            const erro = new Error(
                "Não foi possível conectar ao Bonjour. Verifique se o Bonjour está em execução."
            );
            erro.offline = true;
            return erro;
        }
    }

    window.Bonjour = Bonjour;

})(window);
