using Crawl.Api.Dtos;
using Crawl.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace Crawl.Api.Controllers;

[ApiController]
[Route("jobs")]
public class JobsController : ControllerBase
{
    private readonly IJobReadService _readService;
    private readonly IJobWriteService _writeService;

    public JobsController(IJobReadService readService, IJobWriteService writeService)
    {
        _readService = readService;
        _writeService = writeService;
    }

    [HttpPost]
    public async Task<ActionResult<JobDto>> Create(
        [FromBody] CreateJobRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.InputUrl))
            return BadRequest("InputUrl is required.");

        if (request.MaxDepth < 0 || request.MaxDepth > 10)
            return BadRequest("MaxDepth must be between 0 and 10.");

        try
        {
            var job = await _writeService.CreateAsync(request, cancellationToken);
            return CreatedAtAction(nameof(GetById), new { jobId = job.Id }, job);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpGet("{jobId:guid}")]
    public async Task<ActionResult<JobDto>> GetById(Guid jobId, CancellationToken cancellationToken)
    {
        var job = await _readService.GetByIdAsync(jobId, cancellationToken);
        if (job is null)
            return NotFound();

        return Ok(job);
    }

    [HttpGet("{jobId:guid}/result")]
    public async Task<ActionResult<IReadOnlyList<PageTreeNodeDto>>> GetResult(
        Guid jobId,
        CancellationToken cancellationToken)
    {
        if (!await _readService.ExistsAsync(jobId, cancellationToken))
            return NotFound();

        var tree = await _readService.GetTreeAsync(jobId, cancellationToken);
        return Ok(tree);
    }

    [HttpGet("history")]
    public async Task<ActionResult<JobHistoryDto>> GetHistory(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken)
    {
        var history = await _readService.GetHistoryAsync(page, pageSize, cancellationToken);
        return Ok(history);
    }
}
