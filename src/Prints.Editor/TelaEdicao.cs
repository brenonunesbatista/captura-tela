using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Prints.Core.Anotacoes;
using Cor = Prints.Core.Anotacoes.Cor;
using RetPixels = Prints.Core.Imagem.Retangulo;

namespace Prints.Editor;

public enum Ferramenta { Selecionar, Seta, Caixa, Elipse, Linha, Texto, Passo, Destaque, Borrar, Tarja, Recorte }

/// <summary>Estilo atual escolhido na barra (cor, espessura, fonte...).</summary>
public sealed record EstiloAtual(Cor Cor, double Espessura, double TamanhoFonte, bool Preencher, bool FundoTexto);

/// <summary>
/// Área de desenho do editor. Trabalha em pixels da imagem: 1 unidade = 1 pixel (o zoom é um
/// LayoutTransform aplicado por fora). Mostra os pixels já com mosaico/tarja aplicados, as
/// marcações vetoriais por cima, a seleção e o que está sendo desenhado.
/// </summary>
public sealed class TelaEdicao : FrameworkElement
{
    private enum Arrasto { Nenhum, Desenhando, Movendo, Redimensionando, Recortando }

    private static readonly Pen BordaSelecao = Congelar(new Pen(Congelar(new SolidColorBrush(Color.FromRgb(0, 0x78, 0xD4))), 1) { DashStyle = DashStyles.Dash });
    private static readonly Brush FundoAlca = Brushes.White;
    private static readonly Brush Escurecer = Congelar(new SolidColorBrush(Color.FromArgb(0x99, 0, 0, 0)));
    private static readonly Brush PreviaMosaico = CriarPreviaMosaico();

    private readonly DocumentoAnotacoes _doc;
    private string _chaveFundo = "";
    private BitmapSource? _fundo;
    private RetPixels _origem;

    private Arrasto _arrasto;
    private Ponto _inicio;
    private Anotacao? _fantasma;
    private Anotacao? _antesDoArrasto;
    private int _alca = -1;
    private Caixa? _recorteEmAndamento;
    private Guid? _selecionada;
    private Guid? _emEdicao;

    public TelaEdicao(DocumentoAnotacoes documento)
    {
        _doc = documento;
        Focusable = true;
        FocusVisualStyle = null;
        ClipToBounds = true;
        Cursor = Cursors.Cross;
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor);
        _doc.Mudou += (_, _) =>
        {
            if (_selecionada is { } id && _doc.Buscar(id) is null) Selecionar(null);
            AtualizarFundo();
            InvalidateVisual();
        };
        AtualizarFundo();
    }

    public Ferramenta Ferramenta
    {
        get => _ferramenta;
        set
        {
            _ferramenta = value;
            Cursor = value == Ferramenta.Selecionar ? Cursors.Arrow : value == Ferramenta.Texto ? Cursors.IBeam : Cursors.Cross;
            _arrasto = Arrasto.Nenhum;
            _fantasma = null;
            _recorteEmAndamento = null;
            AtualizarFundo();
            InvalidateVisual();
        }
    }
    private Ferramenta _ferramenta = Ferramenta.Seta;

    /// <summary>Quantas unidades de tela por pixel da imagem (para alças e tolerâncias de tamanho constante).</summary>
    public double EscalaVisual { get; set; } = 1;

    public Func<EstiloAtual> Estilo { get; set; } = () => new EstiloAtual(Cor.Vermelho, 4, 24, false, false);

    public Guid? Selecionada => _selecionada;

    /// <summary>Pixel da imagem original no canto superior esquerdo desta área.</summary>
    public RetPixels Origem => _origem;

    public event EventHandler? SelecaoMudou;

    /// <summary>Pedido para abrir a caixa de texto (texto novo ou existente).</summary>
    public event EventHandler<Texto>? EditarTexto;

    /// <summary>A ferramenta terminou o trabalho (ex.: recorte aplicado) e a janela pode voltar para Selecionar.</summary>
    public event EventHandler? FerramentaConcluida;

    public void Selecionar(Guid? id)
    {
        if (_selecionada == id) return;
        _selecionada = id;
        SelecaoMudou?.Invoke(this, EventArgs.Empty);
        InvalidateVisual();
    }

    /// <summary>Esconde um texto enquanto ele está sendo editado na caixa de texto.</summary>
    public void MarcarEmEdicao(Guid? id)
    {
        _emEdicao = id;
        InvalidateVisual();
    }

    public Point ParaTela(Ponto p) => new(p.X - _origem.X, p.Y - _origem.Y);

    // ----- Fundo (pixels com mosaico e tarja) -----

    private void AtualizarFundo()
    {
        var inteira = _ferramenta == Ferramenta.Recorte;
        var chave = $"{inteira}|{_doc.Recorte}|" + string.Join(";", _doc.Anotacoes.Where(a => a.AlteraPixels).Select(a => a.ToString()));
        if (chave == _chaveFundo && _fundo is not null) return;
        _chaveFundo = chave;

        var pixels = _doc.RenderizarPixels(aplicarRecorte: !inteira);
        _fundo = ConversorImagem.ParaBitmap(pixels);
        var novaOrigem = inteira ? _doc.Original.Limites : _doc.AreaFinal;
        if (novaOrigem != _origem)
        {
            _origem = novaOrigem;
            InvalidateMeasure();
        }
    }

    protected override Size MeasureOverride(Size disponivel) => new(_origem.Largura, _origem.Altura);

    // ----- Desenho -----

    protected override void OnRender(DrawingContext dc)
    {
        if (_fundo is null) return;
        dc.DrawImage(_fundo, new Rect(0, 0, _origem.Largura, _origem.Altura));
        dc.PushTransform(new TranslateTransform(-_origem.X, -_origem.Y));

        foreach (var a in DocumentoAnotacoes.OrdemDeDesenho(_doc.Anotacoes))
        {
            if (a.Id == _emEdicao) continue;
            if (_fantasma is not null && a.Id == _fantasma.Id) continue; // está sendo movida/redimensionada
            RenderizadorAnotacoes.Desenhar(dc, a);
        }

        if (_fantasma is not null) DesenharFantasma(dc, _fantasma);

        if (_selecionada is { } id && (_fantasma?.Id == id ? _fantasma : _doc.Buscar(id)) is { } sel && id != _emEdicao)
            DesenharSelecao(dc, sel);

        if (_ferramenta == Ferramenta.Recorte) DesenharRecorte(dc);
        dc.Pop();
    }

    private void DesenharFantasma(DrawingContext dc, Anotacao a)
    {
        switch (a)
        {
            case Mosaico m:
                dc.DrawRectangle(PreviaMosaico, BordaSelecao, Ret(m.Area));
                break;
            case Tarja t:
                dc.DrawRectangle(new SolidColorBrush(RenderizadorAnotacoes.ParaWpf(t.Cor)), null, Ret(t.Area));
                break;
            default:
                RenderizadorAnotacoes.Desenhar(dc, a);
                break;
        }
    }

    private void DesenharSelecao(DrawingContext dc, Anotacao a)
    {
        var margem = 3 / EscalaVisual;
        var pen = new Pen(BordaSelecao.Brush, 1 / EscalaVisual) { DashStyle = DashStyles.Dash };
        dc.DrawRectangle(null, pen, Ret(a.Limites.Expandir(margem)));
        var lado = 9 / EscalaVisual;
        var penAlca = new Pen(BordaSelecao.Brush, 1.5 / EscalaVisual);
        foreach (var p in Alcas(a))
            dc.DrawRectangle(FundoAlca, penAlca, new Rect(p.X - lado / 2, p.Y - lado / 2, lado, lado));
    }

    private void DesenharRecorte(DrawingContext dc)
    {
        Caixa? area = _recorteEmAndamento ?? (_doc.Recorte is { } r ? new Caixa(r.X, r.Y, r.Largura, r.Altura) : null);
        if (area is not { } c) return;
        var tudo = new Rect(0, 0, _doc.Original.Largura, _doc.Original.Altura);
        dc.DrawGeometry(Escurecer, null, new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(tudo), new RectangleGeometry(Ret(c))));
        dc.DrawRectangle(null, new Pen(Brushes.White, 1.5 / EscalaVisual), Ret(c));
    }

    // ----- Mouse -----

    private Ponto PontoImagem(MouseEventArgs e)
    {
        var p = e.GetPosition(this);
        return new Ponto(p.X + _origem.X, p.Y + _origem.Y);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        Focus();
        var p = PontoImagem(e);
        _inicio = p;

        if (e.ClickCount == 2 && Encontrar(p) is Texto duplo)
        {
            Selecionar(duplo.Id);
            EditarTexto?.Invoke(this, duplo);
            e.Handled = true;
            return;
        }

        switch (_ferramenta)
        {
            case Ferramenta.Selecionar:
                if (_selecionada is { } id && _doc.Buscar(id) is { } sel && AlcaSob(sel, p) is var alca and >= 0)
                {
                    _arrasto = Arrasto.Redimensionando;
                    _alca = alca;
                    _antesDoArrasto = sel;
                }
                else if (Encontrar(p) is { } alvo)
                {
                    Selecionar(alvo.Id);
                    _arrasto = Arrasto.Movendo;
                    _antesDoArrasto = alvo;
                }
                else
                {
                    Selecionar(null);
                    return;
                }
                break;
            case Ferramenta.Recorte:
                _arrasto = Arrasto.Recortando;
                _recorteEmAndamento = new Caixa(p.X, p.Y, 0, 0);
                break;
            case Ferramenta.Texto:
                // Clique num texto existente edita; em outro lugar cria um novo.
                var est = Estilo();
                var texto = Encontrar(p) as Texto
                            ?? new Texto(p, "") { Cor = est.Cor, TamanhoFonte = est.TamanhoFonte, ComFundo = est.FundoTexto };
                Selecionar(texto.Id);
                EditarTexto?.Invoke(this, texto);
                e.Handled = true;
                return;
            default:
                _arrasto = Arrasto.Desenhando;
                _fantasma = Criar(p, p);
                break;
        }
        CaptureMouse();
        e.Handled = true;
        InvalidateVisual();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_arrasto == Arrasto.Nenhum)
        {
            if (_ferramenta == Ferramenta.Selecionar)
            {
                var p0 = PontoImagem(e);
                Cursor = _selecionada is { } id && _doc.Buscar(id) is { } s && AlcaSob(s, p0) >= 0 ? Cursors.SizeAll
                       : Encontrar(p0) is not null ? Cursors.Hand : Cursors.Arrow;
            }
            return;
        }

        var p = Limitar(PontoImagem(e));
        var shift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
        switch (_arrasto)
        {
            case Arrasto.Desenhando:
                _fantasma = Criar(_inicio, shift ? Restringir(_inicio, p) : p, _fantasma?.Id);
                break;
            case Arrasto.Movendo when _antesDoArrasto is not null:
                _fantasma = _antesDoArrasto.Mover(p.X - _inicio.X, p.Y - _inicio.Y);
                break;
            case Arrasto.Redimensionando when _antesDoArrasto is not null:
                _fantasma = Redimensionar(_antesDoArrasto, _alca, p);
                break;
            case Arrasto.Recortando:
                _recorteEmAndamento = Caixa.EntrePontos(_inicio, p);
                break;
        }
        InvalidateVisual();
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (_arrasto == Arrasto.Nenhum) return;
        ReleaseMouseCapture();
        var arrasto = _arrasto;
        _arrasto = Arrasto.Nenhum;
        var p = Limitar(PontoImagem(e));
        var moveu = p.DistanciaAte(_inicio) * EscalaVisual >= 3;

        switch (arrasto)
        {
            case Arrasto.Desenhando:
                if (_ferramenta == Ferramenta.Passo)
                {
                    var est = Estilo();
                    var passo = new Passo(_inicio, _doc.ProximoPasso()) { Cor = est.Cor, Espessura = est.Espessura };
                    _doc.Adicionar(passo);
                    Selecionar(passo.Id);
                }
                else if (moveu && _fantasma is not null && Grande(_fantasma))
                {
                    _doc.Adicionar(_fantasma);
                    Selecionar(_fantasma.Id);
                }
                break;
            case Arrasto.Movendo or Arrasto.Redimensionando when moveu && _fantasma is not null:
                _doc.Substituir(_fantasma);
                break;
            case Arrasto.Recortando:
                if (_recorteEmAndamento is { Largura: >= 4, Altura: >= 4 } c)
                {
                    _doc.DefinirRecorte(c.ParaPixels());
                    _recorteEmAndamento = null;
                    FerramentaConcluida?.Invoke(this, EventArgs.Empty);
                }
                _recorteEmAndamento = null;
                break;
        }
        _fantasma = null;
        _antesDoArrasto = null;
        InvalidateVisual();
        e.Handled = true;
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        if (_arrasto == Arrasto.Nenhum) return;
        _arrasto = Arrasto.Nenhum;
        _fantasma = null;
        _recorteEmAndamento = null;
        InvalidateVisual();
    }

    // ----- Teclado -----

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled) return;
        if (_selecionada is not { } id || _doc.Buscar(id) is not { } sel) return;
        var passo = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? 10 : 1;
        Anotacao? nova = e.Key switch
        {
            Key.Left => sel.Mover(-passo, 0),
            Key.Right => sel.Mover(passo, 0),
            Key.Up => sel.Mover(0, -passo),
            Key.Down => sel.Mover(0, passo),
            _ => null,
        };
        if (nova is not null)
        {
            _doc.Substituir(nova);
            e.Handled = true;
        }
        else if (e.Key is Key.Delete or Key.Back)
        {
            _doc.Remover(id);
            e.Handled = true;
        }
    }

    // ----- Regras -----

    private Anotacao Criar(Ponto a, Ponto b, Guid? id = null)
    {
        var est = Estilo();
        var caixa = Caixa.EntrePontos(a, b);
        Anotacao nova = _ferramenta switch
        {
            Ferramenta.Seta => new Seta(a, b) { Cor = est.Cor, Espessura = est.Espessura },
            Ferramenta.Linha => new Linha(a, b) { Cor = est.Cor, Espessura = est.Espessura },
            Ferramenta.Caixa => new Moldura(caixa) { Cor = est.Cor, Espessura = est.Espessura, Preenchido = est.Preencher },
            Ferramenta.Elipse => new Elipse(caixa) { Cor = est.Cor, Espessura = est.Espessura, Preenchido = est.Preencher },
            Ferramenta.Destaque => new Destaque(caixa) { Cor = est.Cor == Cor.Vermelho ? Cor.Amarelo : est.Cor },
            Ferramenta.Borrar => new Mosaico(caixa),
            Ferramenta.Tarja => new Tarja(caixa),
            Ferramenta.Passo => new Passo(a, _doc.ProximoPasso()) { Cor = est.Cor, Espessura = est.Espessura },
            _ => new Linha(a, b),
        };
        return id is { } mesmo ? nova with { Id = mesmo } : nova;
    }

    private bool Grande(Anotacao a) => a switch
    {
        AnotacaoDePontos p => p.Inicio.DistanciaAte(p.Fim) * EscalaVisual >= 5,
        AnotacaoDeArea r => r.Area.Largura >= 2 && r.Area.Altura >= 2,
        _ => true,
    };

    /// <summary>Shift: linhas a 0/45/90 graus e áreas quadradas.</summary>
    private Ponto Restringir(Ponto a, Ponto b)
    {
        var d = b - a;
        if (_ferramenta is Ferramenta.Seta or Ferramenta.Linha)
        {
            var angulo = Math.Round(Math.Atan2(d.Y, d.X) / (Math.PI / 4)) * (Math.PI / 4);
            var comp = d.Comprimento;
            return new Ponto(a.X + Math.Cos(angulo) * comp, a.Y + Math.Sin(angulo) * comp);
        }
        var lado = Math.Max(Math.Abs(d.X), Math.Abs(d.Y));
        return new Ponto(a.X + Math.Sign(d.X == 0 ? 1 : d.X) * lado, a.Y + Math.Sign(d.Y == 0 ? 1 : d.Y) * lado);
    }

    private Ponto Limitar(Ponto p) =>
        new(Math.Clamp(p.X, 0, _doc.Original.Largura), Math.Clamp(p.Y, 0, _doc.Original.Altura));

    /// <summary>Marcação mais à frente sob o ponto.</summary>
    private Anotacao? Encontrar(Ponto p)
    {
        var tolerancia = 6 / EscalaVisual;
        foreach (var a in DocumentoAnotacoes.OrdemDeDesenho(_doc.Anotacoes).Reverse())
        {
            var acerta = a switch
            {
                AnotacaoDePontos s => DistanciaAoSegmento(p, s.Inicio, s.Fim) <= Math.Max(s.Espessura, tolerancia),
                Passo passo => p.DistanciaAte(passo.Centro) <= passo.Raio + tolerancia,
                _ => a.Limites.Expandir(tolerancia / 2).Contem(p),
            };
            if (acerta) return a;
        }
        return null;
    }

    private static IReadOnlyList<Ponto> Alcas(Anotacao a) => a switch
    {
        AnotacaoDePontos s => [s.Inicio, s.Fim],
        AnotacaoDeArea r => [new(r.Area.X, r.Area.Y), new(r.Area.Direita, r.Area.Y), new(r.Area.Direita, r.Area.Baixo), new(r.Area.X, r.Area.Baixo)],
        _ => [],
    };

    private int AlcaSob(Anotacao a, Ponto p)
    {
        var alcas = Alcas(a);
        var raio = 8 / EscalaVisual;
        for (var i = 0; i < alcas.Count; i++)
            if (alcas[i].DistanciaAte(p) <= raio) return i;
        return -1;
    }

    private static Anotacao Redimensionar(Anotacao a, int alca, Ponto p) => a switch
    {
        AnotacaoDePontos s when alca == 0 => s with { Inicio = p },
        AnotacaoDePontos s => s with { Fim = p },
        AnotacaoDeArea r => r with
        {
            Area = Caixa.EntrePontos(p, alca switch
            {
                0 => new Ponto(r.Area.Direita, r.Area.Baixo),
                1 => new Ponto(r.Area.X, r.Area.Baixo),
                2 => new Ponto(r.Area.X, r.Area.Y),
                _ => new Ponto(r.Area.Direita, r.Area.Y),
            }),
        },
        _ => a,
    };

    private static double DistanciaAoSegmento(Ponto p, Ponto a, Ponto b)
    {
        var ab = b - a;
        var comp2 = ab.X * ab.X + ab.Y * ab.Y;
        if (comp2 < 1e-9) return p.DistanciaAte(a);
        var t = Math.Clamp(((p.X - a.X) * ab.X + (p.Y - a.Y) * ab.Y) / comp2, 0, 1);
        return p.DistanciaAte(new Ponto(a.X + ab.X * t, a.Y + ab.Y * t));
    }

    private static Rect Ret(Caixa c) => new(c.X, c.Y, c.Largura, c.Altura);

    private static Brush CriarPreviaMosaico()
    {
        // Xadrez cinza: só uma prévia enquanto arrasta; ao soltar, o mosaico real aparece.
        var grupo = new DrawingGroup();
        grupo.Children.Add(new GeometryDrawing(new SolidColorBrush(Color.FromArgb(0xC0, 0x80, 0x80, 0x80)), null, new RectangleGeometry(new Rect(0, 0, 12, 12))));
        grupo.Children.Add(new GeometryDrawing(new SolidColorBrush(Color.FromArgb(0xC0, 0xB0, 0xB0, 0xB0)), null, new RectangleGeometry(new Rect(0, 0, 6, 6))));
        grupo.Children.Add(new GeometryDrawing(new SolidColorBrush(Color.FromArgb(0xC0, 0xB0, 0xB0, 0xB0)), null, new RectangleGeometry(new Rect(6, 6, 6, 6))));
        var pincel = new DrawingBrush(grupo) { TileMode = TileMode.Tile, Viewport = new Rect(0, 0, 12, 12), ViewportUnits = BrushMappingMode.Absolute };
        pincel.Freeze();
        return pincel;
    }

    private static T Congelar<T>(T objeto) where T : Freezable
    {
        objeto.Freeze();
        return objeto;
    }
}
