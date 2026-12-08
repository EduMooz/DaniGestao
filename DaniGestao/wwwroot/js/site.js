// =========================================================
// Dani Daoud • Gestão — pequenos ajustes de usabilidade
// =========================================================

// 1) Campos de dinheiro: aceita "92.50" ou "92,50" (o servidor espera vírgula)
document.querySelectorAll("form").forEach((form) => {
  form.addEventListener("submit", () => {
    form.querySelectorAll("[data-dinheiro], [data-decimal]").forEach((campo) => {
      let v = campo.value.trim().replace(/\s|R\$/g, "");
      if (v === "") v = "0";
      // Só ponto (ex.: 92.50) → troca por vírgula. Se já tem vírgula, mantém (ex.: 1.250,00).
      if (!v.includes(",")) v = v.replace(".", ",");
      campo.value = v;
    });
  });
});

// 2) Máscara simples de telefone: (16) 99999-9999
document.querySelectorAll('[data-mascara="telefone"]').forEach((campo) => {
  campo.addEventListener("input", () => {
    const d = campo.value.replace(/\D/g, "").slice(0, 11);
    if (d.length <= 2) campo.value = d.length ? `(${d}` : "";
    else if (d.length <= 6) campo.value = `(${d.slice(0, 2)}) ${d.slice(2)}`;
    else if (d.length <= 10) campo.value = `(${d.slice(0, 2)}) ${d.slice(2, 6)}-${d.slice(6)}`;
    else campo.value = `(${d.slice(0, 2)}) ${d.slice(2, 7)}-${d.slice(7)}`;
  });
});

// 3) Estoque: botões + / − usam a quantidade digitada no meio
document.querySelectorAll(".ajuste-form").forEach((form) => {
  const qtd = form.querySelector("[data-ajuste]");
  form.querySelectorAll('button[name="quantidade"]').forEach((botao) => {
    const sinal = Number(botao.value) < 0 ? -1 : 1;
    botao.addEventListener("click", () => {
      // aceita decimais (ex.: 1,5 m); o servidor espera vírgula
      let t = (qtd.value || "").trim();
      if (t.includes(",")) t = t.replace(/\./g, "").replace(",", ".");
      const n = parseFloat(t) > 0 ? parseFloat(t) : 1;
      botao.value = String(sinal * n).replace(".", ",");
    });
  });
});

// 4) Some com as mensagens de sucesso depois de alguns segundos
document.querySelectorAll(".alert-sucesso").forEach((alerta) => {
  setTimeout(() => bootstrap.Alert.getOrCreateInstance(alerta).close(), 5000);
});

// 5) Máscaras de CPF (000.000.000-00), CPF/CNPJ e CEP (00000-000)
// CPF ou CNPJ no mesmo campo: até 11 números = CPF; mais que isso (ou com letra) = CNPJ 00.000.000/0000-00.
// O CNPJ alfanumérico (desde julho de 2026) pode ter letras nas 12 primeiras posições.
document.querySelectorAll('[data-mascara="cpf-cnpj"]').forEach((campo) => {
  const dica = campo.closest("div")?.querySelector("[data-tipo-documento]");
  const textoDica = dica?.textContent;

  const formatar = () => {
    const d = campo.value.toUpperCase().replace(/[^0-9A-Z]/g, "").slice(0, 14);
    const ehCnpj = d.length > 11 || /[A-Z]/.test(d);
    if (!ehCnpj) {
      campo.value = d
        .replace(/^(\d{3})(\d)/, "$1.$2")
        .replace(/^(\d{3})\.(\d{3})(\d)/, "$1.$2.$3")
        .replace(/\.(\d{3})(\d)/, ".$1-$2");
    } else {
      campo.value = d
        .replace(/^(\w{2})(\w)/, "$1.$2")
        .replace(/^(\w{2})\.(\w{3})(\w)/, "$1.$2.$3")
        .replace(/^(\w{2})\.(\w{3})\.(\w{3})(\w)/, "$1.$2.$3/$4")
        .replace(/\/(\w{4})(\w)/, "/$1-$2");
    }
    if (dica) {
      dica.textContent = d.length === 11 && !ehCnpj ? "CPF (pessoa)"
        : d.length === 14 ? "CNPJ (empresa)"
        : textoDica;
    }
  };
  campo.addEventListener("input", formatar);
  if (campo.value) formatar();
});
document.querySelectorAll('[data-mascara="cpf"]').forEach((campo) => {
  campo.addEventListener("input", () => {
    const d = campo.value.replace(/\D/g, "").slice(0, 11);
    campo.value = d
      .replace(/^(\d{3})(\d)/, "$1.$2")
      .replace(/^(\d{3})\.(\d{3})(\d)/, "$1.$2.$3")
      .replace(/\.(\d{3})(\d)/, ".$1-$2");
  });
});
document.querySelectorAll('[data-mascara="cep"]').forEach((campo) => {
  campo.addEventListener("input", () => {
    const d = campo.value.replace(/\D/g, "").slice(0, 8);
    campo.value = d.length > 5 ? `${d.slice(0, 5)}-${d.slice(5)}` : d;
  });
});

// 6) CEP: busca o endereço no ViaCEP (precisa de internet) e preenche os campos vazios
document.querySelectorAll("[data-busca-cep]").forEach((campo) => {
  const form = campo.closest("form");
  const status = form.querySelector("[data-cep-status]");
  const endereco = form.querySelector("[data-cep-endereco]");
  const cidade = form.querySelector("[data-cep-cidade]");
  let ultimo = "";

  campo.addEventListener("input", async () => {
    const cep = campo.value.replace(/\D/g, "");
    if (cep.length !== 8 || cep === ultimo) return;
    ultimo = cep;
    if (status) status.textContent = "Buscando endereço...";
    try {
      const resposta = await fetch(`https://viacep.com.br/ws/${cep}/json/`);
      const dados = await resposta.json();
      if (dados.erro) {
        if (status) status.textContent = "CEP não encontrado. Preencha o endereço à mão.";
        return;
      }
      if (endereco && !endereco.value.trim()) {
        endereco.value = [dados.logradouro, dados.bairro].filter(Boolean).join(", ");
        endereco.focus();
        // coloca o cursor depois da rua para digitar o número
        const pos = (dados.logradouro || "").length;
        endereco.setSelectionRange(pos, pos);
      }
      if (cidade && !cidade.value.trim()) cidade.value = `${dados.localidade}/${dados.uf}`;
      if (status) status.textContent = "Endereço preenchido. Complete com o número.";
    } catch {
      if (status) status.textContent = "Sem internet para buscar o CEP. Preencha à mão.";
    }
  });
});

// 7) Regras de senha forte (login e backup): marca em verde cada regra cumprida enquanto digita.
//    A conferência que vale é a do servidor (RegraSenha.cs); aqui é só para ajudar.
document.querySelectorAll("[data-regras-senha]").forEach((lista) => {
  const campo = document.getElementById(lista.dataset.regrasSenha);
  const confirmacao = document.getElementById(lista.dataset.confirmacao);
  if (!campo) return;

  const regras = {
    tamanho: (s) => s.length >= 8,
    letra: (s) => /\p{L}/u.test(s),
    numero: (s) => /\d/.test(s),
    especial: (s) => /[^\p{L}\d\s]/u.test(s),
    iguais: (s) => s.length > 0 && confirmacao !== null && confirmacao.value === s
  };
  const atualizar = () => {
    lista.querySelectorAll("[data-regra]").forEach((item) => {
      const regra = regras[item.dataset.regra];
      item.classList.toggle("ok", !!regra && regra(campo.value));
    });
  };
  campo.addEventListener("input", atualizar);
  confirmacao?.addEventListener("input", atualizar);
  atualizar();
});
