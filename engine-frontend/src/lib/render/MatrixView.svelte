<script lang="ts">
	import { theme } from '../stores/theme';
	import { pickActive, routePick } from '../stores/picker';
	import { noHighlights, type Highlights, type MatrixSnapshot } from './snapshots';

	interface Props {
		matrix: MatrixSnapshot;
		highlights?: Highlights;
		trail?: Highlights;
	}

	let { matrix, highlights = noHighlights, trail = noHighlights }: Props = $props();

	let canvas = $state<HTMLCanvasElement>();
	let boxWidth = $state(600);
	let hover = $state<{ row: number; column: number } | null>(null);

	const cell = $derived(
		Math.max(3, Math.min(44, Math.floor(boxWidth / Math.max(1, matrix.columns))))
	);
	const width = $derived(matrix.columns * cell);
	const height = $derived(matrix.rows * cell);

	// Values 1.. cycle through the pastel fills; zero is empty paper; negatives get the rust tint.
	const palette = ['--green', '--violet', '--sand', '--mint', '--orange'];

	function css(name: string): string {
		return getComputedStyle(document.documentElement).getPropertyValue(name).trim();
	}

	function draw(): void {
		if (!canvas) return;
		const ratio = window.devicePixelRatio || 1;
		canvas.width = width * ratio;
		canvas.height = height * ratio;
		const ctx = canvas.getContext('2d');
		if (!ctx) return;
		ctx.setTransform(ratio, 0, 0, ratio, 0, 0);

		const colors = palette.map(css);
		const line = css('--line');
		const ink = css('--ink');
		const rust = css('--rust');
		const paper = css('--card');
		const accent = css('--green-strong');
		const showText = cell >= 20;
		const showGrid = cell >= 8;

		ctx.fillStyle = paper;
		ctx.fillRect(0, 0, width, height);
		ctx.font = `${Math.min(14, Math.floor(cell / 2.4))}px "JetBrains Mono", monospace`;
		ctx.textAlign = 'center';
		ctx.textBaseline = 'middle';

		for (let row = 0; row < matrix.rows; row++) {
			for (let column = 0; column < matrix.columns; column++) {
				const value = matrix.cells[row * matrix.columns + column];
				if (value !== 0) {
					ctx.fillStyle = value < 0 ? rust : colors[(value - 1) % colors.length];
					ctx.globalAlpha = value < 0 ? 0.35 : 1;
					ctx.fillRect(column * cell, row * cell, cell, cell);
					ctx.globalAlpha = 1;
				}
				if (showText && value !== 0) {
					ctx.fillStyle = ink;
					ctx.fillText(String(value), column * cell + cell / 2, row * cell + cell / 2 + 1);
				}
			}
		}

		if (showGrid) {
			ctx.strokeStyle = line;
			ctx.lineWidth = 1;
			ctx.beginPath();
			for (let r = 0; r <= matrix.rows; r++) {
				ctx.moveTo(0, r * cell + 0.5);
				ctx.lineTo(width, r * cell + 0.5);
			}
			for (let c = 0; c <= matrix.columns; c++) {
				ctx.moveTo(c * cell + 0.5, 0);
				ctx.lineTo(c * cell + 0.5, height);
			}
			ctx.stroke();
		}

		ctx.fillStyle = accent;
		ctx.globalAlpha = 0.28;
		for (const [row, column] of trail.cells) ctx.fillRect(column * cell, row * cell, cell, cell);
		for (const range of trail.ranges)
			ctx.fillRect(range.column * cell, range.row * cell, range.width * cell, range.height * cell);
		ctx.globalAlpha = 0.45;
		for (const [row, column] of highlights.cells)
			ctx.fillRect(column * cell, row * cell, cell, cell);
		for (const range of highlights.ranges)
			ctx.fillRect(range.column * cell, range.row * cell, range.width * cell, range.height * cell);
		ctx.globalAlpha = 1;

		ctx.strokeStyle = accent;
		ctx.lineWidth = 3;
		for (const [row, column] of highlights.cells)
			ctx.strokeRect(column * cell + 1.5, row * cell + 1.5, cell - 3, cell - 3);
		for (const range of highlights.ranges)
			ctx.strokeRect(
				range.column * cell + 1.5,
				range.row * cell + 1.5,
				range.width * cell - 3,
				range.height * cell - 3
			);
		if (hover) {
			ctx.strokeStyle = ink;
			ctx.lineWidth = 2;
			ctx.strokeRect(hover.column * cell + 1, hover.row * cell + 1, cell - 2, cell - 2);
		}
	}

	$effect(() => {
		// redraw whenever the data, size, highlights, hover or theme change
		void [matrix, cell, highlights, trail, hover, $theme];
		draw();
	});

	function locate(event: MouseEvent): { row: number; column: number } | null {
		if (!canvas) return null;
		const rect = canvas.getBoundingClientRect();
		const column = Math.floor(((event.clientX - rect.left) / rect.width) * matrix.columns);
		const row = Math.floor(((event.clientY - rect.top) / rect.height) * matrix.rows);
		return row >= 0 && row < matrix.rows && column >= 0 && column < matrix.columns
			? { row, column }
			: null;
	}
</script>

<div class="flex flex-col gap-2">
	<div
		bind:clientWidth={boxWidth}
		class="max-h-[30rem] overflow-auto rounded-pop border border-line"
	>
		<canvas
			bind:this={canvas}
			style="width: {width}px; height: {height}px"
			class="block {$pickActive ? 'cursor-crosshair' : ''}"
			aria-label="Matrix, {matrix.rows} rows by {matrix.columns} columns"
			onmousemove={(event) => (hover = locate(event))}
			onmouseleave={() => (hover = null)}
			onclick={(event) => {
				const at = locate(event);
				if (at) routePick({ row: at.row, column: at.column });
			}}
		></canvas>
	</div>
	<p class="h-4 text-[11.5px] text-muted">
		{#if hover}
			row {hover.row}, column {hover.column}: {matrix.cells[
				hover.row * matrix.columns + hover.column
			]}
		{/if}
	</p>
</div>
