using Revisions.Core.Calculatrice;
using Xunit;

namespace Revisions.Tests;

/// <summary>Matrices de l'énoncé chargées dans la calculatrice, et « detA » sans parenthèses.</summary>
public class ExtractionMatricesTests
{
    [Fact]
    public void Lit_des_matrices_de_toutes_tailles()
    {
        const string enonce = @"On donne $$A = \begin{pmatrix} 1 & 2 & 3 & 4 \\ 5 & 6 & 7 & 8 \\ 9 & 10 & 11 & 12 \end{pmatrix} \qquad B = \begin{pmatrix} 1 & 0 \\ 0 & 1 \\ 2 & 2 \\ -1 & 3 \end{pmatrix}$$";
        var m = ExtractionMatrices.Extraire([enonce]);
        Assert.Equal(["A", "B"], m.Select(x => x.Nom));
        Assert.Equal("3×4", m[0].Matrice.Taille);
        Assert.Equal("4×2", m[1].Matrice.Taille);
        Assert.Equal(new Rationnel(12), m[0].Matrice[2, 3]);
        Assert.Equal(new Rationnel(-1), m[1].Matrice[3, 0]);
    }

    [Fact]
    public void Accepte_fractions_virgules_et_autres_parentheses()
    {
        const string texte = @"$C = \left(\begin{array}{cc} \frac{1}{2} & -2{,}5 \\ 0 & -\dfrac{3}{4} \end{array}\right)$ et $D = \begin{bmatrix} 1 & 2 \\ 3 & 4 \\ \end{bmatrix}$";
        var m = ExtractionMatrices.Extraire([texte]);
        Assert.Equal(["C", "D"], m.Select(x => x.Nom));
        Assert.Equal(new Rationnel(1, 2), m[0].Matrice[0, 0]);
        Assert.Equal(new Rationnel(-5, 2), m[0].Matrice[0, 1]);
        Assert.Equal(new Rationnel(-3, 4), m[0].Matrice[1, 1]);
        Assert.Equal("2×2", m[1].Matrice.Taille);
    }

    [Fact]
    public void Ignore_les_inconnues_les_resultats_et_les_noms_reserves()
    {
        const string texte = @"$X = \begin{pmatrix} x \\ y \end{pmatrix}$, $A^{-1} = \begin{pmatrix} 1 & 0 \\ 0 & 1 \end{pmatrix}$, " +
                             @"$2.A = \begin{pmatrix} 2 \end{pmatrix}$, $I = \begin{pmatrix} 1 \end{pmatrix}$, $M = \begin{pmatrix} 0 & 1 \\ 1 & 0 \end{pmatrix}$";
        var m = ExtractionMatrices.Extraire([texte]);
        Assert.Equal(["M"], m.Select(x => x.Nom));
    }

    [Fact]
    public void Premiere_definition_l_emporte()
    {
        var m = ExtractionMatrices.Extraire([@"$A = \begin{pmatrix} 1 \end{pmatrix}$", @"$A = \begin{pmatrix} 2 \end{pmatrix}$"]);
        Assert.Single(m);
        Assert.Equal(Rationnel.Un, m[0].Matrice[0, 0]);
    }

    [Theory]
    [InlineData("detA", "-2")]
    [InlineData("det A", "-2")]
    [InlineData("det A*2", "-4")]
    [InlineData("2detA", "-4")]
    [InlineData("det A^2", "4")]
    public void Det_sans_parentheses(string expression, string attendu)
    {
        var c = new Calculateur();
        c.DefinirMatrice("A", new MatriceRationnelle(2, 2, (i, j) => i * 2 + j + 1)); // (1 2 ; 3 4)
        Assert.Equal(attendu, Formatage.Texte(c.Evaluer(expression), false));
    }
}
