using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PericoOnFire_2026.BD.Datos;
using PericoOnFire_2026.BD.Datos.Entity;
using PericoOnFire_2026.Repositorio.Repositorios;
using PericoOnFire_2026.Shared.DTOs;
using PericoOnFire_2026.Shared.ENUM;


namespace PericoOnFire_2026.Server.Controllers
{
    [ApiController]
    [Route("api/Subcategoria")]
    public class SubcategoriasController : ControllerBase
    {
        private readonly ISubcategoriaRepositorio repositorio;
        private readonly MiDbContext context;
        public SubcategoriasController(ISubcategoriaRepositorio repositorio, MiDbContext context)
        {
            this.repositorio = repositorio;
            this.context = context;
        }
        [AllowAnonymous]
        [HttpGet]
        public async Task<ActionResult<List<SubcategoriaListadoDTO>>> Get()
        {
            var lista = await context.Subcategorias
                .Include(s => s.Categoria)
                .Where(s => s.EstadoRegistro != EnumEstadoRegistro.borrado)
                .Select(s => new SubcategoriaListadoDTO
                {
                    Id = s.Id,
                    IdCategoria = s.IdCategoria,
                    NombreSubcategoria = s.NombreSubcategoria,
                    NombreCategoria = s.Categoria.NombreCategoria
                })
                .ToListAsync();

            return Ok(lista);
        }

        [AllowAnonymous]
        [HttpGet("{id:int}")]
        public async Task<ActionResult<Subcategoria>> Get(int id)
        {
            var entidad = await repositorio.SelectById(id);

            if (entidad == null)
                return NotFound();

            return entidad;
        }

        [AllowAnonymous]
        [HttpGet("Categoria/{idCategoria:int}")]
        public async Task<ActionResult<List<Subcategoria>>> GetByCategoria(int idCategoria)
        {
            var lista = await repositorio.SelectByCategoria(idCategoria);
            return Ok(lista.Where(x => x.EstadoRegistro != EnumEstadoRegistro.borrado).ToList());
        }

        [Authorize(Roles = "Administracion")]
        [HttpPost]
        public async Task<ActionResult<int>> Post(SubcategoriaCrearDTO dto)
        {
            var existeCategoria = await context.Categorias
                .AnyAsync(c => c.Id == dto.IdCategoria);

            if (!existeCategoria)
            {
                return BadRequest($"No existe la categoría con Id {dto.IdCategoria}.");
            }

            var subcategoria = new Subcategoria
            {
                IdCategoria = dto.IdCategoria,
                NombreSubcategoria = dto.NombreSubcategoria,
                EstadoRegistro = EnumEstadoRegistro.activo
            };

            var id = await repositorio.Insert(subcategoria);

            return Ok(id);
        }

        [Authorize(Roles = "Administracion")]
        [HttpPut("{id:int}")]
        public async Task<ActionResult> Put(int id, SubcategoriaCrearDTO dto)
        {
            var subcategoria = await repositorio.SelectById(id);
            if (subcategoria == null)
                return NotFound();

            subcategoria.NombreSubcategoria = dto.NombreSubcategoria;
            subcategoria.IdCategoria = dto.IdCategoria;

            var ok = await repositorio.Update(id, subcategoria);
            if (!ok)
                return BadRequest();
            return NoContent();
        }

        [Authorize(Roles = "Administracion")]
        [HttpDelete("{id:int}")]
        public async Task<ActionResult> Delete(int id)
        {
            var productosActivos = context.Productos
                .Where(p => p.IdSubcategoria == id && p.EstadoRegistro != EnumEstadoRegistro.borrado);

            // Las promos son productos que viven en la subcategoría "Promos": se avisa distinto
            // para que se sepa que se eliminan desde la sección Promos.
            var tienePromos = await productosActivos.AnyAsync(p => p.ComponentesPromo.Any());
            if (tienePromos)
                return Conflict(new
                {
                    error = "No se puede eliminar la subcategoría porque todavía tiene promos cargadas. " +
                            "Eliminá esas promos desde la sección Promos primero."
                });

            var tieneProductos = await productosActivos.AnyAsync();
            if (tieneProductos)
                return Conflict(new
                {
                    error = "No se puede eliminar la subcategoría porque todavía tiene productos. " +
                            "Eliminá esos productos o pasalos a otra subcategoría primero."
                });

            try
            {
                var ok = await repositorio.Delete(id);

                if (!ok)
                    return NotFound();

                return NoContent();
            }
            catch (InvalidOperationException)
            {
                // Quedan productos dados de baja que figuran en pedidos viejos: se da de baja la subcategoría.
                context.ChangeTracker.Clear();
                var baja = await context.Subcategorias.FirstOrDefaultAsync(x => x.Id == id);
                if (baja == null)
                    return NotFound();

                baja.EstadoRegistro = EnumEstadoRegistro.borrado;
                await context.SaveChangesAsync();
                return NoContent();
            }
        }
    }
}